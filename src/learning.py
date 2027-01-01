# SPDX-License-Identifier: GPL-3.0-only
# Copyright (C) 2026 YiShi contributors
"""Context cards backed by the bundled Princeton WordNet and original examples."""
import difflib
import re
import unicodedata
import zipfile
from functools import lru_cache
from pathlib import Path
from translate import CN, Local, cn_locale
from voice import ROOT, live_text

PART = {"noun": "名词", "verb": "动词", "adj": "形容词", "adv": "副词"}
# Standalone translation models frequently turn adverbs into imperatives
# and adjectives into noun phrases. Keep WordNet's sense and sample, while
# supplying short bilingual glosses for common study words.
GLOSSES = {
    "carefully": "仔细地，小心地", "careful": "仔细的，小心的", "important": "重要的",
    "likely": "可能的，很可能", "clearly": "清楚地，显然", "eventually": "最终，终于",
    "frequently": "频繁地，经常", "immediately": "立刻，马上", "gradually": "逐渐地",
    "usually": "通常，平常", "recently": "最近，近来", "currently": "目前，当前",
    "accurate": "准确的，精确的", "available": "可获得的，有空的", "convenient": "方便的",
    "efficient": "效率高的", "effective": "有效的，生效的", "essential": "必要的，必不可少的",
    "necessary": "必要的，需要的", "responsible": "负责任的，负责的", "significant": "重要的，显著的",
    "opportunity": "机会，时机", "challenge": "挑战，质疑", "ability": "能力，本领",
    "benefit": "益处，使受益", "drawback": "缺点，不利之处", "station": "车站，站点",
    "deadline": "截止日期，最后期限", "instructions": "指示，使用说明", "library": "图书馆，藏书",
}
TEACH = {}
for line in Path(__file__).with_name("phrases.tsv").read_text(encoding="utf-8-sig").splitlines():
    if line.strip() and not line.startswith("#"):
        key, meaning, note, sentence, translation = line.split("\t")
        for k in key.split("|"):
            TEACH[k] = (meaning, note, sentence, translation)

# Keep the examples in the exercises searchable even when a smaller build
# ships without the optional multilingual speech models.
lessons = Path(__file__).with_name("lessons.tsv")
if lessons.is_file():
    for line in lessons.read_text(encoding="utf-8-sig").splitlines():
        if not line.strip() or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) not in (7, 9):
            continue
        kind, _, prompt, translation, key, meaning, note = cols[:7]
        # Very short gap-fill answers like 'by' are often context dependent.
        if kind == "D" or len(key) > 4:
            TEACH.setdefault(key.lower().replace("’", "'"),
                             (meaning, note, prompt.replace("___", key), translation))


def pieces(s, lang):
    from say import numbers
    s = unicodedata.normalize("NFKC", s)
    if lang == "tr":
        s = s.translate(str.maketrans({"I": "ı", "İ": "i"}))
    s = s.casefold().replace("’", "'")
    if lang in CN:
        s = cn_locale(s, "zh")
    if lang in CN or lang == "en":
        s = numbers(s, lang in CN)
    if lang == "en":
        for short, full in (("won't", "will not"), ("can't", "can not"), ("cannot", "can not"),
                            ("i'm", "i am"), ("let's", "let us"), ("'ve", " have"), ("'ll", " will"),
                            ("'re", " are"), ("n't", " not")):
            s = s.replace(short, full)
    if lang in CN or lang in ("ja", "ko"):
        return re.findall(r"[a-z0-9]+|[^\W_]", s)
    return re.findall(r"[^\W_]+(?:'[^\W_]+)*", s)


def compare(expected, heard, lang):
    original, trial = pieces(expected, lang), pieces(heard, lang)
    match = difflib.SequenceMatcher(None, original, trial, autojunk=False)
    misses, extras = [], []
    total = 0
    for kind, a, b, c, d in match.get_opcodes():
        if kind == "equal":
            total += b-a
        else:
            misses.extend(original[a:b])
            extras.extend(trial[c:d])
    return {"heard": heard, "matched": total, "count": len(original),
            "missed": misses[:12], "extra": extras[:12]}


@lru_cache(maxsize=1)
def dictionary():
    archive = zipfile.ZipFile(ROOT / "wordnet.zip")
    db = {}
    for pos in PART:
        index = {}
        for row in archive.read("wordnet/index."+pos).splitlines():
            if row.startswith(b" "):
                continue
            cols = row.split()
            count = int(cols[2])
            begin = 6 + int(cols[3])
            index[cols[0].decode("ascii")] = tuple(int(c) for c in cols[begin:begin+min(count, 4)])
        exceptions = {}
        for line in archive.read("wordnet/"+pos+".exc").decode("ascii").splitlines():
            parts = line.split()
            if len(parts)>1:
                exceptions[parts[0]] = parts[1]
        db[pos] = (index, exceptions, archive.read("wordnet/data."+pos))
    archive.close()
    return db


def roots(word, exceptions):
    if word in exceptions:
        yield exceptions[word]
    yield word
    for tail, alt in (("ies", "y"), ("ing", ""), ("ing", "e"), ("es",""), ("ed",""), ("ed","e"),
                      ("s",""), ("er",""), ("est",""), ("'s","")):
        if len(word)>len(tail)+1 and word.endswith(tail):
            stem = word[:-len(tail)]
            yield stem+alt
            if len(stem)>2 and stem[-1] == stem[-2]:
                yield stem[:-1]


def senses(word):
    word = word.lower().replace(" ", "_")
    for pos, (index, exceptions, data) in dictionary().items():
        for stem in roots(word, exceptions):
            if stem not in index:
                continue
            for rank, offset in enumerate(index[stem]):
                end = data.find(b"\n", offset)
                entry = data[offset:end].decode("utf8", "replace")
                terms, _, gloss = entry.partition("|")
                words = terms.split()
                synonyms = [s.replace("_", " ") for s in words[4:4+2*int(words[3],16):2] if s.lower() != stem]
                definition = gloss.strip().split('"')[0].strip(" ;")
                examples = [s.strip() for s in re.findall(r'"([^"]+)"', gloss) if 4<len(s)<140]
                sample = next((s for s in examples if stem.replace("_", " ") in s.lower()), "")
                yield rank, PART[pos], stem.replace("_", " "), definition, sample, synonyms
            break


@lru_cache(maxsize=1)
def translator():
    return Local()


def card(text, lang, dst, context=""):
    text = text.strip()
    if not text or len(text)>160 or len(context)>650:
        raise ValueError("Invalid card length")
    key = text.lower().replace("’", "'")
    meaning = hint = sample = gloss = pron = sample_zh = ""
    lemma = text
    related = []
    if lang == "en":
        from say import phonemes
        try:
            ph = phonemes(text, lang)
        except OSError:
            ph = ""
        # A stress mark in the model vocabulary precedes a vowel within
        # the syllable. Suppress those timing marks in this reading aid.
        pron = ph.replace("ˈ", "").replace("ˌ", "").translate(str.maketrans({"A":"eɪ","I":"aɪ","O":"oʊ","W":"aʊ","Y":"ɔɪ",
                                          "ʤ":"dʒ","ʧ":"tʃ","ᵻ":"ɪ","ᵊ":"ə","ɹ":"r"}))
        if key in TEACH:
            meaning, hint, sample, sample_zh = TEACH[key]
        else:
            try:
                items = list(senses(key))
            except (OSError, zipfile.BadZipFile):
                items = []
            if items:
                # Prefer a concrete usage example over a word in isolation.
                around = set(pieces(context,"en")) - set("a an the in on of as or i it is at to and".split()) - {key}
                def cost(item):
                    rank, pos, base, desc, sentence, group = item
                    same = len(around.intersection(pieces(desc+" "+sentence, "en")))
                    return rank + (.94 if not sentence else 0) - min(2,same)*.71
                rank, part, lemma, gloss, sample, related = min(items,key=cost)
                hint = part + ("  ·  原形 "+lemma if key != lemma else "")
                if related:
                    hint += "  ·  同义表达 " + "、".join(related[:3])
                if sample:
                    sample = sample[0].upper()+sample[1:]
                    if sample[-1] not in "?!.":
                        sample += "."
    if lang == "en" and not meaning:
        meaning = GLOSSES.get(key, "")
        if not gloss and not hint and not meaning:
            hint = "词典未收录这个写法，当前释义由本地翻译提供。"
    if lang != "en":
        hint = "本地翻译参考。单词在不同句子中的含义可能不同。"
    if dst in CN and meaning:
        meaning = cn_locale(meaning,dst)
    else:
        meaning = live_text(translator(), text, lang, dst)
    if not sample:
        sample = context or text
    if sample == text:
        example = meaning
    elif sample_zh and dst in CN:
        example = cn_locale(sample_zh, dst)
    else:
        example = live_text(translator(), sample, lang, dst)
    return {"lemma": lemma, "pron": pron, "meaning": meaning, "note": hint,
            "definition": gloss, "example": sample, "exampleTo": example,
            "original": sample != context and sample != text}
