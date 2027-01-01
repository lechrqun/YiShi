# SPDX-License-Identifier: GPL-3.0-only
# Copyright (C) 2026 YiShi contributors
"""Streaming endpoint detection and local ASR. 16 kHz signed little-endian PCM.

This module has no device access. Each channel owns its own recurrent state,
pre-roll, direction and translation model. No audio or text is persisted.
"""
import math
import unicodedata
import re
import os
from collections import deque

import numpy as np
import ctranslate2 as ct
import onnxruntime as ort
from translate import assets, AdaptiveModel, LEAN, THREADS
from translate import MODELS, CN, normalize_greeting, greeting_hypothesis, complete_greeting, Local, dialogue_result, dialogue_clauses, join_dialogue, address_zh, cn_locale, cleanup, source_text, engine_name, valid, quick_reply, UNSAFE_RESULT, keep_facts, protect_money, unmask_money

ROOT = MODELS / "voice"
RATE = 16000
FRAME = 512
LANGS = frozenset("en zh zt ja ko fr de es it pt ru uk nl tr pl".split())


def network(path, threads, reuse=False):
    opt = ort.SessionOptions()
    opt.intra_op_num_threads = min(threads, THREADS)
    if LEAN and not reuse:
        opt.enable_cpu_mem_arena = False
        opt.enable_mem_pattern = False
    opt.inter_op_num_threads = 1
    opt.log_severity_level = 3
    opt.add_session_config_entry("session.intra_op.allow_spinning", "0")
    return ort.InferenceSession(str(path), sess_options=opt, providers=["CPUExecutionProvider"])


def render_pcm(samples, rate):
    """Keep a short lead-in and release, without trimming pauses between words."""
    import base64
    if samples.size > rate * 76 or not np.isfinite(samples).all():
        raise ValueError("Invalid synthesized audio")
    active = np.flatnonzero(np.abs(samples) > .0038)
    if not len(active):
        raise ValueError("Silent audio")
    start = max(0, int(active[0]) - int(rate * .052))
    end = min(samples.size, int(active[-1]) + int(rate * .083))
    data = samples[start:end].copy()
    fade = min(len(data) // 4, int(rate * .007))
    if fade:
        data[:fade] *= np.linspace(0., 1., fade, dtype=np.float32)
        data[-fade:] *= np.linspace(1., 0., fade, dtype=np.float32)
    pcm = np.rint(np.clip(data, -1, 1) * 32767).astype("<i2")
    return {"audio": base64.b64encode(pcm.tobytes()).decode("ascii"), "rate": rate}


def waveform(pcm):
    return np.frombuffer(pcm, dtype="<i2").astype(np.float32) / 32768


def melbank():
    # 80 area-normalized Slaney triangular filters for a 400-sample window.
    scale = math.log(6.4) / 27
    mel = np.linspace(0, 15 + math.log(8) / scale, 82)
    hz = np.where(mel < 15, mel * (200 / 3), 1000 * np.exp(scale * (mel - 15)))
    f = np.arange(201) * 40
    below = (f - hz[:-2, None]) / np.diff(hz)[:-1, None]
    above = (hz[2:, None] - f) / np.diff(hz)[1:, None]
    filt = np.maximum(0, np.minimum(below, above)) * (2 / (hz[2:] - hz[:-2]))[:, None]
    return filt.astype(np.float32)


def alphabet():
    # Inverse of the byte-to-Unicode alphabet used by the BPE vocabulary.
    chars = list(range(33, 127)) + list(range(161, 173)) + list(range(174, 256))
    remap = {chr(i): i for i in chars}
    unused = [i for i in range(256) if i not in chars]
    remap.update({chr(i + 256): value for i, value in enumerate(unused)})
    return remap


def repeated_draft(text, seconds):
    # A very fast loop can differ only in punctuation or accents. Ask the
    # decoder for full context rather than splicing out a true repetition.
    if seconds <= 0 or len(text) < 22:
        return False
    import unicodedata
    letters="".join(c for c in unicodedata.normalize("NFKD",text.casefold()) if c.isalnum())
    return len(letters)>max(20,seconds*16) and bool(re.search(r"(.{4,36}?)\1{2}",letters))

class Recognizer:
    def __init__(self, enhanced=False):
        self.enhanced = enhanced
        path = assets("listen").parent/"hearing-small" if enhanced else assets("listen")/"asr"
        self.window = np.hanning(401)[:-1].astype(np.float32)
        self.mel = melbank()
        self.bytes = alphabet()
        self.model = AdaptiveModel("asr", ct.models.Whisper, path, min(5, max(2, (os.cpu_count() or 4)//2)),
                                   2304 if enhanced else 1536)
        self.vocab = (path / "vocabulary.txt").read_text(encoding="utf-8").split("\n")
        self.tokens = {s: i for i, s in enumerate(self.vocab) if s.startswith("<|")}
        self.eos = self.tokens["<|endoftext|>"]

    def features(self, wave, live=False):
        # CTranslate2 accepts variable encoder lengths. Keep real samples
        # plus a quiet tail, rounded to a whole second (even mel count).
        # Practice keeps the full context for its one graded transcription.
        raw = np.pad(wave, (0, 400))
        raw = np.pad(raw, (200, 0), mode="reflect")
        windows = np.lib.stride_tricks.sliding_window_view(raw, 400)[::160][:3000]
        spectrum = np.fft.rfft(windows * self.window, axis=-1)
        power = np.square(np.abs(spectrum)).astype(np.float32)
        energy = np.maximum(self.mel @ power.T, 1e-10)
        log = np.log10(energy)
        floor = max(-10., float(log.max()) - 8.)
        length = min(3000, max(500, ((log.shape[1]+199)//100)*100)) if live else 3000
        out = np.full((1, 80, length), (floor + 4) / 4, dtype=np.float32)
        out[0, :, :log.shape[1]] = (np.maximum(floor, log) + 4) / 4
        return ct.StorageView.from_array(out)

    def numeral_context(self, holidays=False):
        # Tokenize a neutral list of individual digit names with this model's
        # own vocabulary. Use it only for a second, independent reading.
        key="_holiday_tokens" if holidays else "_numbers"
        if not hasattr(self, key):
            reverse = {b:c for c,b in self.bytes.items()}
            terms=(" 常见节日：新年、春节、元旦、元宵、中秋、端午、国庆、圣诞、生日。" if holidays else
                   " 数字是零、一、二、三、四、五、六、七、八、九。")
            text = "".join(reverse[b] for b in terms.encode())
            tokens = {s:i for i,s in enumerate(self.vocab[:self.eos])}
            ids = [self.tokens["<|startofprev|>"]]
            while text:
                length = next(i for i in range(min(32,len(text)),0,-1) if text[:i] in tokens)
                ids.append(tokens[text[:length]])
                text = text[length:]
            setattr(self,key,ids)
        return getattr(self,key)

    def infer(self, wave, lang, partial=False, live=False, numeral=False, holidays=False):
        if lang not in LANGS:
            raise ValueError("Unsupported language")
        if wave.size < 1500 or np.max(np.abs(wave)) < .0018:
            return ""
        source = "zh" if lang in CN else lang
        seed = [self.tokens["<|" + x + "|>"] for x in
                ("startoftranscript", source, "transcribe", "notimestamps")]
        if numeral or holidays:
            seed = self.numeral_context(holidays) + seed
        length = min(210, 20 + int(17 * len(wave) / RATE)) + max(0,len(seed)-4)
        out = self.model.generate(self.features(wave, live), [seed], beam_size=1 if partial else 3,
                                  max_length=length, return_no_speech_prob=True,
                                  return_scores=True, no_repeat_ngram_size=4)[0]
        if (not out.scores or not out.sequences_ids or out.no_speech_prob > .84 or out.scores[0] < -1.48):
            if live and not partial and not holidays:
                return self.infer(wave, lang)
            return ""
        text = "".join(self.vocab[i] for i in out.sequences_ids[0] if i < self.eos)
        text = bytes(self.bytes[c] for c in text if c in self.bytes).decode("utf8", "ignore").strip()
        text = re.sub(r"\s+", " ", text)
        if repeated_draft(text,len(wave)/RATE):
            if live and not partial and not holidays:
                return self.infer(wave, lang, numeral=numeral)
            return ""
        if re.search(r"(.)\1{7}|(.{3,28}?)\2{3}", text) or not any(c.isalnum() for c in text):
            return ""
        return cn_locale(text, lang)



def prepare_group(local, units, a, b):
    """Batch independent, short EN->ZH units without reducing the beam or skipping the normal post-checks."""
    if a!="en" or b not in CN or len(units)<2:
        return {}
    inputs={}
    for text in units:
        for part in re.split(r"(?<=[.!?])\s+(?=[A-Z])",text.strip()):
            if not part or len(part)>200 or quick_reply(part,a,b) or dialogue_clauses(part,a,b):
                continue
            src = protect_money(source_text(part,a))[0]
            if src:
                inputs[src]=None
    sources=list(inputs)
    if len(sources)<2:
        return {}
    output={}
    model=local.model(engine_name(a,b))
    for i in range(0,len(sources),3):
        group=sources[i:i+3]
        if len(group)<2: break
        try:
            values=model.translate(group,b)
        except (RuntimeError, MemoryError, ValueError):
            # Retain the per-sentence retry on a tight machine.
            break
        output.update(zip(group,values))
    return output

def call_digits(text):
    # Mandarin ASR emits either digit strings or individual spoken numerals.
    # A number is not an echo once it has been spelled out in the target language.
    s = unicodedata.normalize("NFKC", text or "").strip()
    s = re.sub(r"[。.!?]+$", "", s).strip()
    s = s.translate(str.maketrans("零〇一幺二两兩三四五六七八九", "00112223456789"))
    if not re.fullmatch(r"[0-9](?:[\s,、]*[0-9]){0,23}", s):
        return ""
    from say import SMALL
    return " ".join(SMALL[int(c)] for c in s if c.isdigit())


def confusing_number(text, src, samples):
    # Whisper may expand leading double-zero into a year, or mistake
    # a decimal point for a spoken zero. Never guess which one the caller meant.
    compact=re.sub(r"[\s、,，]", "", text).rstrip("。.!！?")
    # Very short, digit-like utterances may be transcribed as two similar
    # sounding syllables followed by a numeral or its homophone. Abstain on
    # a garbled fragment, but leave words like 零零后 and normal prose alone.
    double = re.fullmatch(r"[零〇令领領灵靈凌][零〇令领領灵靈寧宁名明][零〇一二三四五六七八九次詞词期刺妻气氣齐齊节節]",compact)
    if double and not call_digits(compact):
        return True
    if not double and not re.fullmatch(r"200\d|0\.\d",compact):
        return False
    try:
        alternative=_asr.infer(np.pad(samples,(2400,0)),src,numeral=True)
    except (KeyError,StopIteration):
        return False
    second=call_digits(alternative)
    return bool(second and second!=call_digits(compact) and
                (second.startswith("zero zero ") or second.startswith("two zero zero ")))


def live_text(local, text, a, b, group=None):
    if not text or a == b:
        return text
    if a in CN and b in CN:
        return cn_locale(text, b)
    units = dialogue_clauses(text.strip(), a, b)
    if units:
        spoken=join_dialogue(units, [live_text(local, unit, a, b) for unit in units], b)
        return keep_facts(text, valid(text, spoken, b))
    short = quick_reply(text, a, b)
    if short:
        return short
    raw = source_text(text.strip(), a)
    source, protected = address_zh(raw) if a in CN and b=="en" else (raw, [])
    source, amounts = protect_money(source)
    candidate = group.get(source) if group else None
    if candidate is None:
        candidate=local.model(engine_name(a, b)).translate([source], b)[0]
    translated = cleanup(candidate, b)
    translated = dialogue_result(raw, unmask_money(translated, amounts), a, b)
    if UNSAFE_RESULT.search(translated) or any(name not in translated for name in protected):
        return ""
    if (a=="en" and b in CN and
        re.search(r"\b(?:are|were|we.re|they.re)\s*meeting\s+(?:at|near|outside|inside|by)\b", raw, re.I) and
        re.search(r"\b(?:station|airport|entrance|gate|platform|stop)\b", raw, re.I) and
        not re.search(r"\b(?:meeting room|conference|seminar|briefing)\b",raw,re.I)):
        translated = translated.replace("开会","碰面").replace("開會","碰面")
    translated = valid(raw, translated, b)
    checked = keep_facts(raw, translated)
    if not checked and translated and a=="en" and b in CN:
        # ASR often normalises spoken hours to bare digits ("before 9?").
        # Only resolve a time-shaped clause when the destination itself
        # has an hour. Recheck every other amount, period and number too.
        if (re.search(r"\b(?:at|before|after|by|around|until)\s+(?:[01]?\d|2[0-3])(?:\s*[?!.。！？,]|\s*$)",raw,re.I)
                and re.search(r"[\d一二三四五六七八九十两兩零〇]\s*[点點时時]",translated)):
            full = re.sub(r"\b((?:at|before|after|by|around|until)\s+(?:[01]?\d|2[0-3]))(?=\s*(?:[?!.。！？,]|$))",
                          r"\1 o'clock",raw,flags=re.I)
            checked = keep_facts(full, translated)
    return checked


def movie_text(local, raw, a, b, allow_mixed=True):
    # A rapid speaker change may land inside the same ASR window. Translate
    # independent sentences separately and retain the source of any rejected
    # fragment. Never use this mixed-language fallback for outgoing speech.
    if not raw:
        return ""
    units = re.split(r"(?<=[。！？!?])\s*|(?<=[a-z]\.)\s+(?=[A-Z])", raw.strip())
    units = [s.strip() for s in units if s.strip()]
    if len(units) < 2 or len(units) > 5 or re.search(r"\b(?:Mr|Mrs|Ms|Dr|Prof|Jr|Sr|St)\.",raw):
        return live_text(local, raw, a, b)
    group = prepare_group(local,units,a,b)
    translated = [live_text(local, unit, a, b, group) for unit in units]
    if not any(translated) or (not allow_mixed and not all(translated)):
        return live_text(local, raw, a, b)
    return join_dialogue(units, [value or text for text,value in zip(units, translated)], b)



def contextual_movie(local, text, src, dst, flight=False,group=None):
    """Translate each turn. Preserve identifiers even when the model expands numbers."""
    if src!="en" or dst not in CN:
        return movie_text(local,text,src,dst)
    def one(raw):
        core=raw.strip(" .!?,…").casefold()
        matches=re.findall(r"(?<!\w)\d{1,3}[A-K](?!\w)",raw,re.I)
        if core=="fine" and raw.rstrip().endswith((".","!")):
            return cn_locale("好吧"+("！" if raw.endswith("!") else "。"),dst)
        if flight:
            if core in {"you're in my seat","you are in my seat","you’re in my seat"}:
                return cn_locale("您坐了我的位子。",dst)
            if core in {"i have it here","i think i have it here"}:
                return cn_locale(("我记得就在这儿。" if "think" in core else "我带着呢。"),dst)
            if core in {"i'll show you","look, i'll show you"}:
                return cn_locale("我给您看。",dst)
            # A cabin is a seating class; a 'coach' in sports still means a trainer.
            if re.search(r"\bcoach\b",raw,re.I) and not re.search(r"\b(team|football|soccer|baseball|basketball|sports|head coach|my coach)\b",raw,re.I):
                raw=re.sub(r"\bcoach(?: class)?\b","economy class",raw,flags=re.I)
            raw=re.sub(r"\bfirst class\b","first-class cabin",raw,flags=re.I)
        simple={"oh god":"天哪","well":"好吧","oh, god":"天哪","oh my god":"天哪","oh my gosh":"天哪","ma'am":"女士","excuse me, ma'am":"打扰一下，女士","sir":"先生",
                "oh":"哦","oh, well":"好吧","uh-huh":"嗯","uh":"呃","um":"嗯","ah":"啊","hey":"嘿","whoa":"哇","oh, no":"糟了",
                "first class":"头等舱","economy class":"经济舱","back there":"在后面","i'm sorry":"对不起","i'm so sorry":"非常抱歉","stop":"住手","enough":"够了"}
        echo=re.fullmatch(r"(hey|oh|ah|no|yes|stop|wait|please|la)(?:[, ]+\1)+",core)
        if echo:
            word={"no":"不","yes":"对","wait":"等等","please":"拜托","la":"啦"}.get(echo[1],simple.get(echo[1],""))
            return cn_locale("，".join([word]*min(3,core.count(echo[1])))+("！" if raw.endswith("!") else "。"),dst)
        vocal=re.match(r"^(?:la[ ,]+){3,}(?=[a-z])",raw,re.I)
        if vocal:
            rest=one(raw[vocal.end():])
            if rest:return cn_locale("啦啦啦……",dst)+rest
        if re.fullmatch(r"oh[, ]+my[, ]+go(?:d|sh)",core):
            return cn_locale("天哪！",dst)
        if re.fullmatch(r"\d+(?:\.\d+)?%",core):
            if core=="100%" and raw.endswith("!"):return cn_locale("百分之百！",dst)
            return cn_locale("百分之"+core[:-1]+("？" if raw.endswith("?") else "！" if raw.endswith("!") else "。"),dst)
        if re.fullmatch(r"(?:oh|well|ah|um|uh)(?:[,. ]+(?:oh|well|ah|um|uh))*",core):
            return cn_locale("，".join(simple.get(x,"嗯") for x in re.findall("[a-z]+",core))+"。",dst)
        if core in simple:
            return cn_locale(simple[core]+("？" if raw.endswith("?") else "！" if raw.endswith("!") else "。"),dst)
        if matches and re.fullmatch(r"(?:yeah|yes|no|right|okay)?[\s,]*\d{1,3}[a-k]",core):
            val=("对，" if core.startswith(("yes","yeah","right")) else "不，" if core.startswith("no") else "")+matches[0].upper()
            return cn_locale(val+("？" if raw.endswith("?") else "。"),dst)
        translated=live_text(local,raw,src,dst,group)
        if not translated and raw.endswith(("...","…")):
            fragment=re.sub(r"^(?:Ah|Oh|Well|Uh|Um),?\s+","",raw.rstrip(".…"),flags=re.I)
            retry=live_text(local,fragment,src,dst) if fragment else ""
            if retry:translated=retry.rstrip("。")+"……"
        if (not translated or any(m.upper() not in translated.upper() for m in matches)):
            alt=local.model(engine_name(src,dst)).translate([raw],dst,review=True)[0]
            better=keep_facts(raw,valid(raw,cleanup(alt,dst),dst))
            if better:translated=better
        if matches and any(m.upper() not in translated.upper() for m in matches):
            chunks=re.split(r"(?<!\w)(\d{1,3}[A-K])(?!\w)",raw,flags=re.I)
            translated="".join(z.upper() if i%2 else (live_text(local,z,src,dst) or z.strip()).rstrip("。") for i,z in enumerate(chunks) if z.strip())
        if flight:
            translated=re.sub("头等舱舱|头等客舱|第一等舱","头等舱",translated)
        return translated
    pieces=re.split(r"(?<=[.!?])\s+(?=[A-Z])",text)
    return join_dialogue(pieces,[one(x) or x for x in pieces],dst) if len(pieces)>1 else one(text)

def file_phrases(model, audio, lang, retry=True):
    """Decode a multi-turn window. Align the words to audio, not equal time slices."""
    if len(audio)<3200 or np.max(np.abs(audio))<.0018:return []
    seed=[model.tokens["<|"+x+"|>"] for x in ("startoftranscript",lang,"transcribe")]
    return model.model.run(lambda backend: _aligned(model, backend, audio, seed, lang, retry))

def _aligned(model, backend, audio, seed, lang, retry):
    encoded=backend.encode(model.features(audio))
    out=backend.generate(encoded,[seed],beam_size=4,max_length=392,no_repeat_ngram_size=5,
                             return_no_speech_prob=True,return_scores=True)[0]
    if out.no_speech_prob>.82 and out.scores[0]<-1 or out.scores[0]<-1.65:return []
    stamps=model.tokens["<|0.00|>"]
    ids=[];cuts=set()
    for i in out.sequences_ids[0]:
        if i>=stamps:cuts.add(len(ids))
        elif i<model.eos:ids.append(i)
    if not ids:return []
    n=len(audio)//160
    marks=backend.align(encoded,seed,[ids],num_frames=n)[0]
    times=[n*10]*(len(ids)+1)
    for word,t in marks.alignments:
        if word<len(times) and times[word]>20*t:times[word]=20*t
    def decode(items):
        chars="".join(model.vocab[i] for i in items)
        return bytes(model.bytes[c] for c in chars if c in model.bytes).decode("utf8","ignore")
    result=[];start=0;boundary=0
    for i in range(1,len(ids)+1):
        if i<len(ids) and not decode([ids[i]]).startswith(" ") and i not in cuts:continue
        part=decode(ids[start:i]).strip()
        elapsed=times[i]-times[start]
        stop=bool(re.search(r"[.!?][\"']?$",part)) and not re.search(r"\b(?:Mr|Mrs|Ms|Dr|U\.S)\.$",part)
        if stop or i in cuts or part.endswith(",") and elapsed>=2050:boundary=i
        if i<len(ids) and elapsed<4900 and len(part)<86 and not (boundary==i and (stop or elapsed>1150)):continue
        end=boundary if i<len(ids) and boundary>start and times[boundary]-times[start]>=1200 else i
        part=decode(ids[start:end]).strip()
        if any(c.isalnum() for c in part) and not re.search(r"(.)\1{7}|(.{4,24}?)\2{3}",part):
            result.append([times[start],max(times[start]+240,times[end]),part])
        start=end
    if retry and n>=1000:
        # Weak timestamps, missing punctuation or an untranscribed tail often
        # indicate a missed speaker. Try two shorter contexts at a soft cut.
        spans=[(b-a,len(s)) for a,b,s in result]
        sparse=any(duration>6300 or duration>3300 and chars<duration*.005 for duration,chars in spans)
        count=sum(s.endswith((".","?","!")) for a,b,s in result)
        broken=(any(not re.search(r"[.?!]", " ".join(s for a,b,s in result[i:i+3])) and result[i+2][1]-result[i][0]>9200 for i in range(len(result)-2)) or count<=1 and n>1300 or not result or sparse or n*10-result[-1][1]>1800)
        if broken:
            energy=np.square(audio[:n*160].reshape(n,160)).mean(axis=1)
            power=np.convolve(energy,np.ones(12)/12,mode="same")
            mid=min(range(int(.4*n),int(.6*n)),key=lambda i:power[i]*(1+abs(i-.5*n)/n))
            cut=mid*160
            left=file_phrases(model,audio[:cut],lang,False)
            right=file_phrases(model,audio[cut:],lang,False)
            second=left+[[a+mid*10,b+mid*10,s] for a,b,s in right]
            def quality(items):
                return (sum(min(len(s),max(5,(b-a)*.024))+6*s.endswith((".","!","?"))-
                        max(0,(b-a)/1000-5)*10 for a,b,s in items))
            if second and quality(second)>quality(result):
                result=second
    return result

# Revisit malformed phrases only in imported English files. A second
# independent decoding is allowed to choose only a complete hypothesis
# actually heard in the audio. Never edit numbers or polarity here.
_WEAK_EN = re.compile(
    r"\bhow\s+(?:long|many (?:hours|days|weeks|months|years))\s+(?:has (?:this|it|that)|is (?:this|that))\s+since\b"
    r"|\b(?:seems?|looks?|feels?|sounds?) like (?:you|i|we|they) (?:have|had) (?:today|yesterday|tomorrow) to (?:me|us|you|him|her|them)\b"
    r"|\b(?:he|she|it) (?:are|were a|am|have been)\s+"
    r"|\b(?:you|we|they) (?:am|is|has been)\s+"
    r"|\b(?:did|didn't) (?:i|he|she|we|you|they) (?:went|took|made|said|came|knew|found|told|left|gave|saw)\b", re.I)
_STABLE_EN = re.compile(r"\b(?:not|no|never|nothing|without|before|after|more|less|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|hundred|thousand|million)\b|n't\b|\d+(?:[.:,]\d+)*|[$%€£]",re.I)
def _choose_heard(original,choices):
    import difflib
    def terms(s):return re.findall(r"[\w']+",s.lower())
    words=terms(original)
    fixed=_STABLE_EN.findall(original.casefold())
    if not _WEAK_EN.search(original) or len(words)<4:return original
    for s,score in choices:
        if (score<max(-.88,choices[0][1]-.34) or _WEAK_EN.search(s)
            or _STABLE_EN.findall(s.casefold())!=fixed
            or len(s)>len(original)+12 or not s.strip()):continue
        other=terms(s)
        if abs(len(words)-len(other))>2 or not other:continue
        # The candidate must preserve both the leading and trailing context.
        if other[0]!=words[0] or other[-1]!=words[-1]:continue
        if difflib.SequenceMatcher(None,words,other,autojunk=False).ratio()<.63:continue
        if original[-1:]=="?" and not s.endswith("?"):continue
        return s
    return original

def _check_turns(model,audio,rows,lang):
    if lang!="en" or not rows:return rows
    quota=2
    for i,row in enumerate(rows):
        a,b,s=row
        if not quota:break
        if not 780<=b-a<=6800 or not _WEAK_EN.search(s):continue
        quota-=1
        # Exclude leading silence and the adjacent speaker. Short, unpadded
        # models can give very different token probabilities across a pause.
        start=max(0,a-130,rows[i-1][1] if i else 0)
        end=min(len(audio)//16,b+460,rows[i+1][0] if i+1<len(rows) else len(audio)//16)
        piece=audio[16*start:16*end]
        seed=[model.tokens["<|"+v+"|>"] for v in ("startoftranscript","en","transcribe","notimestamps")]
        try:
            out=model.model.generate(model.features(piece),[seed],beam_size=7,num_hypotheses=7,
                max_length=116,return_no_speech_prob=True,return_scores=True,no_repeat_ngram_size=4)[0]
            if out.no_speech_prob>.72 or not out.scores:continue
            def decode(seq):
                text="".join(model.vocab[idx] for idx in seq if idx<model.eos)
                return bytes(model.bytes[c] for c in text if c in model.bytes).decode("utf8","ignore").strip()
            choices=[(decode(seq),score) for seq,score in zip(out.sequences_ids,out.scores)]
            row[2]=_choose_heard(s,choices)
        except (RuntimeError,ValueError,IndexError,KeyError):
            # Optional review never invalidates the original timestamped pass.
            continue
    return rows

def coalesce_file(rows):
    """Keep very short speaker changes readable, without delaying subsequent turns."""
    built=[]
    for a,b,s in rows:
        s=re.sub(r"\b((?:[\w']+[ ,.?!]+){4,10})\1",r"\1",s,flags=re.I).strip()
        if built:
            p=built[-1]
            gap=a-p[1]
            # A 4.9s recognition window can bisect a noun group. Keep the
            # continuation with its head, never with the next speaker's reply.
            if (0<=gap<=330 and not p[2].endswith((".", "!", "?", "…", ":", '"'))
                    and s[:1].islower() and b-p[0]<=7350 and len(p[2])+len(s)<126
                    and a-p[0]>=3500 and not re.search(r"[.!?]\s+\w",s)):
                p[1]=max(p[1],b)
                p[2]+=" "+s
                continue
            if p[2].endswith((".","!","?")) and a-p[0]>=1000 and s[:1].isupper() and b-a>=240:
                built.append([a,b,s])
                continue
            if gap<=250 and (a-p[0]<600 or b-a<450 or
                    not p[2].endswith((".","!","?")) and s[:1].islower() and b-p[0]<4800) and b-p[0]<=5600 and len(p[2])+len(s)<96:
                p[1]=max(p[1],b)
                p[2]+=" "+s
                continue
        built.append([a,b,s])
    for row in built:
        # Collapse runaway decoding of the same short reply within one cue.
        parts=re.split(r"(?<=[.!?])\s+",row[2].strip())
        if len(parts)>=2 and len(set(parts))==1 and row[1]-row[0]<650*len(parts):
            row[2]=parts[0]
    return built

def cabin_context(state,heard):
    if re.search(r"\b(?:airplane|airline|flight attendant|boarding pass|cabin crew|seat \d+[A-K]|on (?:this|the) plane)\b",heard,re.I):
        state.flight=True
    for code in re.findall(r"(?<!\w)\d{1,3}[A-K](?!\w)",heard,re.I):
        state.seats=getattr(state,"seats",set())|{code.upper()}
    if getattr(state,"seats",None) and re.search(r"\b(?:first class|economy class|aisle seat|window seat)\b",heard,re.I):
        state.flight=True
    if getattr(state,"flight",False):
        # Only correct a homophone for a previously heard seat, never a distance.
        heard=re.sub(r"\b([Hh]ave|[Tt]ake) a C(?= (?:right (?:up )?there|over there|here)\b|[.!?])",r"\1 a seat",heard)
        def recover(m):
            return m[1]+m[2]+"B" if m[2]+"B" in getattr(state,"seats",set()) else m[0]
        heard=re.sub(r"(\bseat(?: number)?(?: is|'s| was)?\s+)(\d{1,3}) (?:bee|be|feet)\b(?! (?:long|away|wide|high))",recover,heard,flags=re.I)
    return heard

def align_file_rows(rows, speech, limit):
    """Trim alignment padding using actual voice activity on this page's media clock."""
    if not rows or not speech:
        return rows
    spans=[]
    for t in speech:
        if not spans or t-spans[-1][1]>256:
            spans.append([max(0,t-32),t,1])
        else:
            spans[-1][1]=t
            spans[-1][2]+=1
    spans=[(a,b) for a,b,n in spans if n>=3]
    adjusted=[]
    for i,(start,end,text) in enumerate(rows):
        upper=min(limit,rows[i+1][0] if i+1<len(rows) else limit)
        # An alignment boundary can land anywhere in the silence between two turns.
        # Do not quantize the word cuts inside uninterrupted speech.
        overlaps=[(a,b) for a,b in spans if min(b,end,upper)-max(start,a)>=96]
        if overlaps:
            first,last=overlaps[0][0],overlaps[-1][1]
            if first>start+95 and first+130<upper:
                start=max(start,first-60)
            if end>last+120:
                end=max(start+160,last+32)
        adjusted.append([start,min(end,upper),text])
    return adjusted


def file_caption(state,audio,last):
    state.file_audio=np.concatenate((getattr(state,"file_audio",np.empty(0,dtype=np.float32)),audio))
    state.file_ms=getattr(state,"file_ms",0)
    lines=[]
    while state.file_audio.size>=28*RATE or last and len(state.file_audio)>0:
        page=state.file_audio[:28*RATE]
        final=last and page.size==state.file_audio.size
        duration=len(page)//16
        # A long music/quiet section must not trigger invented dialogue.
        vad=Channel(_vad,state.src,state.dst)
        speech=[(i+1)*32 for i in range(page.size//FRAME) if vad.score(page[i*FRAME:(i+1)*FRAME])>.36]
        rows=file_phrases(_asr,page,state.src) if len(speech)>=4 else []
        # Use a small amount of right context when a sentence straddles windows.
        advance=duration
        if rows and not final:
            after=next((j for j in range(len(rows)-1,0,-1) if 20100<=rows[j][0]<=26200),None)
            if after is not None:
                advance=rows[after][0];rows=rows[:after]
        # Retry time ranges with active speech but no plausible caption.
        if rows:
            fixed=[]
            for j,row in enumerate(rows):
                a,b,text=row
                finish=rows[j+1][0] if j+1<len(rows) else advance
                if finish-a>6200 and (b-a>6150 or finish-b>1800):
                    detector=Channel(_vad,state.src,state.dst)
                    recovered=[]
                    for voice,partial in detector.capture(page[16*a:16*finish],True,True,False):
                        spoken=movie_final(voice,state.src)
                        if spoken:recovered.append([a+32*detector.start,min(finish,a+32*detector.finish),spoken])
                    if sum(len(x[2]) for x in recovered)>len(text)+4:
                        fixed.extend(recovered)
                        continue
                fixed.append(row)
            rows=fixed
        if not rows and duration>=400:
            # Keep the regular speech detector as a fallback on sparse audio.
            pieces=Channel(_vad,state.src,state.dst)
            for sound,partial in pieces.capture(page,True,True,False):
                raw=movie_final(sound,state.src)
                if raw:rows.append([pieces.start*32,pieces.finish*32,raw])
        rows=coalesce_file(align_file_rows(rows,speech,advance))
        rows=_check_turns(_asr,page,rows,state.src)
        group=prepare_group(state.local,[r[2] for r in rows],state.src,state.dst)
        for i,(begin,end,heard) in enumerate(rows):
            upper=rows[i+1][0] if i+1<len(rows) else advance
            end=min(upper,max(begin+650,end+110))
            if end<=begin or not any(begin-250<=t<=end+250 for t in speech):continue
            heard=cabin_context(state,heard)
            translated=contextual_movie(state.local,heard,state.src,state.dst,getattr(state,"flight",False),group)
            s=begin+state.file_ms;e=end+state.file_ms
            lines.append(dict(heard=heard,translated=translated,partial=False,startMs=s,endMs=e))
        if final:advance=duration
        state.file_ms+=advance
        state.file_audio=state.file_audio[advance*16:].copy() if advance>0 and not final else np.empty(0,dtype=np.float32)
    return {"lines":lines,"speaking":False,"cursorMs":state.file_ms}

def movie_final(samples, src):
    # A beam may stop immediately after the first speaker in a rapid
    # exchange. A greedy pass with a short tail can recover the second.
    # Require agreement on the prefix rather than trusting the longest text.
    def tidy(text):
        # A partial last clause can be an ASR echo of the completed clause.
        # Never coalesce two complete sentences or short repeated replies.
        pieces=re.split(r"(?<=[.!?。！？])\s*",text)
        if len(pieces)>1 and len(pieces[-1])>=15:
            from difflib import SequenceMatcher
            before=pieces[-2].rstrip(".!?。！？").casefold()
            if SequenceMatcher(None,before,pieces[-1].casefold()).ratio()>.89:
                return text[:-len(pieces[-1])].rstrip()
        return text
    best = tidy(_asr.infer(samples, src, live=True))
    if best and samples.size < RATE*1.42:
        return best
    other = tidy(_asr.infer(np.pad(samples, (0,4096)), src, partial=True, live=True))
    if not other or other == best:
        return best
    key = lambda s: re.sub(r"[\W_]", "", s.casefold())
    a, b = key(best), key(other)
    if not a:
        return other
    if b.startswith(a) and len(b)>len(a)+1:
        tail = b[len(a):]
        if len(tail)>=5 and tail in a or len(b)>len(a)+int(samples.size/RATE*19):
            return best
        return other
    if a==b and len(re.findall(r"[.!?。！？]",other))>len(re.findall(r"[.!?。！？]",best)):
        return other
    return best

def turn_quiet_frames(staged, finish, src, voiced, outgoing):
    # Only locally prepared turns can shorten the wait. A numerically reported
    # code can continue after a pause. Never fast-close a digit or an ellipsis.
    if not staged or staged[0]!=finish or not staged[2]:
        return 22
    text=staged[1].strip()
    if not text or text.endswith(("...","……","..","。。","…")):
        return 22
    if outgoing and src in CN and voiced>=7:
        unit=text.rstrip("。.!！")
        if complete_greeting(text) or re.fullmatch(r"(?:早上好|晚上好|晚安|再见|再見|明天见|明天見|谢谢你|謝謝你|非常感谢|非常感謝|不客气|不客氣)[啊呀哦啦]?",unit):
            return 8
        if call_digits(text):
            return 22
        # Question particles close a Chinese sentence even without punctuation.
        if voiced>=11 and 3<=len(text)<=54 and re.search(r"(?:吗|嗎|么|麼|呢)[?？]?$",text) and not re.search(r"(?:怎么|怎麼|什么|什麼)[?？]?$",text):
            return 12
        if voiced>=12 and 5<=len(text) and text.endswith(("？","?","！","!")):
            return 13
    if not text.endswith(("?","!","？","！",".","。")):
        return 22
    if len(text.split())<5 and not (src in CN and len(text)>=9):
        return 22
    return 14 if outgoing and voiced>=18 else 18


class Channel:
    """One independent channel of Silero VAD with a short hangover."""
    def __init__(self, detector, src, dst):
        self.vad = detector
        self.local = Local()
        self.src = src
        self.dst = dst
        self.pending = np.empty(0, np.float32)
        self.memory = np.zeros((2, 1, 128), np.float32)
        self.context = np.zeros(64, np.float32)
        self.sr = np.array(RATE, dtype=np.int64)
        self.history = deque(maxlen=7)
        self.cursor = 0
        self.reset()

    def reset(self):
        self.frames = []
        self.voiced = self.quiet = 0
        self.last_partial = 0
        self.preview = ("", "")
        self.staged = None
        self.preparing = self.tried_end = False
        self.levels = []
        self.soft = 0
        self.start = self.finish = self.cursor

    def score(self, block):
        window = np.concatenate((self.context, block)).reshape(1, -1)
        prediction, self.memory = self.vad.run(None, {"input": window, "state": self.memory, "sr": self.sr})
        self.context = block[-64:].copy()
        return float(prediction[0, 0])

    def capture(self, audio, flush=False, movie=False, preview=True, outgoing=False):
        batch = np.concatenate((self.pending, audio))
        target = batch.size - batch.size % FRAME
        self.pending = batch[target:].copy()
        for block in batch[:target].reshape(-1, FRAME):
            self.cursor += 1
            probability = self.score(block)
            voiced = probability > (.26 if self.frames else .49)
            if not self.frames:
                if not voiced:
                    self.history.append(block.copy())
                    continue
                self.frames = list(self.history)
                self.history.clear()
                self.start = max(0,self.cursor-3)
            self.frames.append(block.copy())
            self.voiced += int(voiced)
            self.quiet = 0 if voiced else self.quiet + 1
            n = len(self.frames)
            if voiced:
                if self.staged:
                    self.preview=("", "")
                self.staged=None
                self.tried_end=False
                self.finish = self.cursor
            elif self.staged and probability>.15:
                self.staged=None
                self.preview=("", "")
            if movie:
                power = float(block @ block) / FRAME
                threshold = min(.000022, .0011 * max(self.levels[-16:], default=0.))
                self.soft = self.soft+1 if power < max(1e-8,threshold) else 0
                self.levels.append(power)
                boundary = (self.quiet >= (4 if n >= 40 else 7)
                            or n >= 45 and self.soft >= 4
                            or n >= 85 and self.soft >= 3)
                if not boundary and n >= 154:
                    # Never discard the tail when no actual pause occurs.
                    # End at the weakest short interval near the end of the
                    # window and carry the unconsumed samples into the next.
                    tail = min(range(4,43),key=lambda k:
                        sum(self.levels[-k-2:-k+2])*(1.0+k/90))
                    self.finish = self.cursor-tail
                    yield np.concatenate(self.frames[:-tail]),False
                    remaining = self.frames[-tail:]
                    levels = self.levels[-tail:]
                    self.reset()
                    self.frames = remaining
                    self.levels = levels
                    self.voiced = tail
                    self.start = self.cursor-tail
                    self.finish = self.cursor
                    continue
            else:
                # A call turn frequently contains a short thinking pause. Keep
                # context across it. Only split sustained speech at the weakest
                # point of a 16 s window, handing the remaining frames forward.
                self.levels.append(float(block @ block) / FRAME)
                need=turn_quiet_frames(self.staged,self.finish,self.src,self.voiced,outgoing) if self.quiet>=8 else 22
                boundary = self.quiet >= need or n >= 360 and self.quiet >= 14
                if not boundary and n >= 500:
                    tail = min(range(6,75),key=lambda k:
                        sum(self.levels[-k-2:-k+2])*(1.0+k/150))
                    self.finish = self.cursor-tail
                    yield np.concatenate(self.frames[:-tail]),False
                    remaining, levels = self.frames[-tail:], self.levels[-tail:]
                    self.reset()
                    self.frames, self.levels = remaining, levels
                    self.voiced = tail
                    self.start, self.finish = self.cursor-tail, self.cursor
                    continue
            if boundary:
                if self.voiced >= 4:
                    yield np.concatenate(self.frames), False
                if movie:
                    # Keep only quiet context after the boundary. It steadies
                    # the recognizer without repeating the previous word.
                    self.history.extend(self.frames[-min(3,max(1,self.quiet,self.soft)):])
                self.reset()
        if flush:
            if self.voiced >= 4:
                yield np.concatenate(self.frames + [self.pending]), False
            self.reset()
            self.pending = np.empty(0, np.float32)
        elif (not movie and preview and self.voiced>=5 and (3 if outgoing else 7)<=self.quiet<=(21 if outgoing and self.src in CN else 11)
              and self.staged is None and not self.tried_end and len(self.frames)<470):
            # Prepare an uncommitted final-quality caption while the microphone
            # remains quiet. The actual end gate, route and recipient checks still
            # run normally. A continuation invalidates this candidate immediately.
            self.tried_end = self.preparing = True
            try:
                tail = np.zeros((22-self.quiet)*FRAME, np.float32)
                yield np.concatenate(self.frames+[tail]), True
            finally:
                self.preparing=False
            # A large audio packet can include the whole trailing pause.
            # Re-check the newly prepared turn without waiting for another packet.
            if (outgoing and self.src in CN and self.quiet>=8 and
                    self.quiet>=turn_quiet_frames(self.staged,self.finish,self.src,self.voiced,outgoing)):
                yield np.concatenate(self.frames),False
                self.reset()
        elif (preview and self.voiced >= (13 if movie else 14 if not LEAN else 18) and self.quiet < 4
              and len(self.frames)-self.last_partial >= (13 if movie else 16 if not self.last_partial and not LEAN else
                                                       min(78 if LEAN else 66, (34 if LEAN else 24)+len(self.frames)//7))):
            self.last_partial = len(self.frames)
            yield np.concatenate(self.frames), True


_asr = _vad = None
channels = {}


def warm(enhanced=None):
    global _asr, _vad
    if _asr is None or enhanced is not None and enhanced != _asr.enhanced:
        try:
            _asr = Recognizer(bool(enhanced))
        except (RuntimeError, OSError, ValueError):
            if not enhanced:
                raise
            _asr = Recognizer(False)
        _vad = network(assets("listen") / "vad.onnx", 1)


def dispatch(req, stream):
    cmd = req["cmd"]
    src, dst = req.get("src", "en"), req.get("dst", "zh")
    if src not in LANGS or dst not in LANGS:
        raise ValueError("Invalid language")
    if cmd == "say_ready":
        if req.get("practiceVoice") is True:
            import natural_zh
            natural_zh._open_voice()
            return {"castDevice":natural_zh._device,"castLoaded":True}
        elif src in {"zh","zt","en"}:
            from say import load_voice, lexicon, styles, SPEAKERS
            lang = "zh" if src in CN else "en"
            load_voice(lang)
            lexicon(lang)
            styles(SPEAKERS[lang][req.get("speaker",0)])
        else:
            from polyglot import prepare
            prepare(src, req.get("speaker", 0), req.get("policy"))
        return {}
    if cmd == "say":
        if req.get("practiceVoice") is True:
            import natural_zh
            result=natural_zh.practice(req["text"],req.get("speaker",0),req.get("speed",1.0),src,req.get("mayLoad",True),req.get("lesson") is True,req.get("callVoice") is True)
            result["castLoaded"]=natural_zh._current is not None
            result["castDevice"]=natural_zh._device
            return result
        if src not in {"zh", "zt", "en"}:
            from polyglot import synthesize
            return synthesize(req["text"], src, req.get("speaker", 0), req.get("speed", 1.0),
                              req.get("policy"))
        from say import synthesize
        return synthesize(req["text"], src, req.get("speaker", 0), req.get("speed", 1.0), req.get("basicOnly") is True)
    if cmd == "word":
        from learning import card
        return card(req["text"], src, dst, req.get("context", ""))
    if cmd == "cold":
        channels.clear()
        return {}
    if cmd == "hear_warm":
        warm(bool(req.get("enhanced")))
        channels.clear()
        if req.get("prepare"):
            for index, a, b in [(0, src, dst)] + ([(1, dst, src)] if req.get("dual") else []):
                state = channels[index] = Channel(_vad, a, b)
                state.local.warm(a, b)
        return {"hearingEnhanced":bool(getattr(_asr,"enhanced",False))}
    length = int(req["bytes"])
    if length < 0 or length > 2 * RATE * 18 or length % 2:
        raise ValueError("Invalid PCM length")
    pcm = stream.read(length)
    if len(pcm) != length:
        raise EOFError
    audio = waveform(pcm)
    warm()
    if cmd == "practice":
        from learning import compare
        text = ""
        channel = Channel(_vad, src, dst)
        if any(not part for _, part in channel.capture(audio, True)):
            text = _asr.infer(audio, src)
        return compare(req["text"], text, src)
    ch = int(req["channel"])
    if ch not in (0, 1):
        raise ValueError("Invalid channel")
    state = channels.get(ch)
    if state is None or (src, dst) != (state.src, state.dst):
        state = channels[ch] = Channel(_vad, src, dst)
    elif req.get("reset"):
        # Drop recurrent audio across playback gaps while retaining the
        # already-loaded translation weights for the next response.
        new = Channel(_vad, src, dst)
        new.local = state.local
        state = channels[ch] = new
    lines = []
    movie = bool(req.get("movie"))
    if movie and req.get("file") and src=="en":
        return file_caption(state,audio,bool(req.get("end")))
    outgoing = ch == 1 and not movie and req.get("express") is True
    for samples, partial in state.capture(audio, bool(req.get("end")), movie, req.get("preview", True), outgoing):
        if not movie and not partial and state.staged and state.staged[0]==state.finish:
            _,spoken,translated=state.staged
            lines.append(dict(heard=spoken,translated=translated,partial=False,startMs=state.start*32,endMs=state.finish*32))
            continue
        final_pass=not partial or state.preparing
        if movie and not partial:
            spoken = movie_final(samples,src)
        elif final_pass and src in CN:
            # Keep the fast partials. For a committed Mandarin turn, use
            # the model's full analysis window and a short quiet onset.
            # This reduces sensitivity to the phase of a headset packet.
            spoken = _asr.infer(np.pad(samples, (2400,0)),src)
            if not spoken:
                spoken = _asr.infer(samples,src,live=True)
        else:
            spoken = _asr.infer(samples, src, not final_pass, live=True)
        if src in CN and spoken:
            if not movie:
                # One corrected transcript for both the caption and the draft.
                # Only complete, recognized greetings are normalized.
                spoken = normalize_greeting(spoken,src)
                if final_pass:
                    alt = greeting_hypothesis(spoken,src)
                    # Very short greetings have few acoustic clues. A neutral
                    # calendar (not the intended sentence) can disambiguate
                    # competing festivals. Require independent agreement on
                    # the entire utterance including the addressee.
                    if not alt and len(spoken)<14:
                        for pattern,holiday in ((r"[元言原圆圓][消销銷宵](?:节|節)?","元宵"),(r"生[育曰]","生日")):
                            match=re.fullmatch("("+pattern+r")(快[乐樂][。.!！]*)",spoken)
                            if match:
                                alt=holiday+(("節" if src=="zt" else "节") if len(match[1])==3 else "")+match[2]
                                break
                    if (not alt and not complete_greeting(spoken) and
                        re.fullmatch(r"[\u3400-\u9fff]{2}快[乐樂][。.!！]*",spoken) and
                        not re.match(r"(?:生日|春节|春節|元宵|中秋|圣诞|聖誕|新年|端午|国庆|國慶|除夕|周末|週末)",spoken)):
                        # An unusual wish alone does not prove it was a holiday.
                        # Require an unprompted decoding with a second onset,
                        # then full corroboration in the calendar check below.
                        other=normalize_greeting(_asr.infer(np.pad(samples,(1600,0)),src,live=False),src)
                        if re.fullmatch(r"[\u3400-\u9fff]{2}快[乐樂][。.!！]*",other):
                            alt=other if complete_greeting(other) else greeting_hypothesis(other,src)
                    if alt and alt!=spoken:
                        for attempt,onset in enumerate((4000,2400) if state.start==0 else (2400,4000)):
                            check=normalize_greeting(_asr.infer(np.pad(samples,(onset,0)),src,live=attempt>0,holidays=True),src)
                            if check and check.rstrip("。.!！")==alt.rstrip("。.!！"):
                                spoken=alt
                                break
                            # Never replace a competing real holiday or a question.
                            if re.search(r"生日|春节|春節|元宵|中秋|圣诞|聖誕|新年|[?？]",check):
                                break
            # Distinguish carrying travel documents from wearing an item.
            spoken = re.sub(r"戴(?=好(?:你的|您的|自己的)?(?:车票|車票|机票|機票|护照|護照|身份证|身分證|行李))", "带" if src=="zh" else "帶", spoken)
        if spoken or not partial:
            mandarin_number = ch == 1 and not movie and src in CN and dst == "en"
            digits = call_digits(spoken) if mandarin_number else ""
            if mandarin_number and final_pass and confusing_number(spoken, src, samples):
                if partial:
                    state.preview = ("", "")
                    continue
                lines.append(dict(heard=spoken, translated="", partial=False, uncertainNumber=True,
                                  startMs=state.start*32, endMs=state.finish*32))
                continue
            if digits:
                if partial and not state.preparing and state.preview == (spoken, digits):
                    continue
                translated = digits
            elif (not state.preparing and spoken and spoken == state.preview[0] and
                    (partial or not re.search(r"[.!?。！？].+\w",spoken))):
                if partial:
                    continue
                translated = state.preview[1]
            else:
                if not final_pass:
                    translated = live_text(state.local, spoken, src, dst)
                else:
                    translated = movie_text(state.local, spoken, src, dst, allow_mixed=movie or ch==0)
            if (mandarin_number and spoken and not partial and not translated
                    and re.fullmatch(r"[\d零〇一二三四五六七八九]{3,}[\u3400-\u9fff]?[。.?!]?",spoken)):
                lines.append(dict(heard=spoken, translated="", partial=False, uncertainNumber=True,
                                  startMs=state.start*32, endMs=state.finish*32))
                continue
            if state.preparing and spoken and translated:
                state.staged = state.finish,spoken,translated
                if (outgoing and src in CN and state.quiet>=8 and
                        state.quiet>=turn_quiet_frames(state.staged,state.finish,src,state.voiced,outgoing)):
                    continue  # The same packet will return the final caption.
                if not outgoing and (spoken,translated)==state.preview:continue
            if partial:
                state.preview = spoken, translated
            # A ready draft allows local TTS work only. It cannot submit a message.
            lines.append(dict(heard=spoken, translated=translated, partial=partial,
                              candidate=bool(outgoing and partial and state.preparing),
                              startMs=state.start*32, endMs=state.finish*32))
    return {"lines": lines, "speaking": bool(state.frames), "cursorMs": state.cursor*32}
