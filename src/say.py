# SPDX-License-Identifier: GPL-3.0-only
# Copyright (C) 2026 YiShi contributors
"""Offline bilingual Kokoro synthesis. No browser, network or disk output."""
import json
import os
import re
import unicodedata
from functools import lru_cache

import numpy as np
from translate import CN, cn_locale
from translate import assets
from voice import network, render_pcm

TTS = assets("voice-en") / "tts"
MANDARIN = assets("voice-zh") / "mandarin"
SPEAKERS = {"en": ("af_heart", "am_michael"), "zh": ("zf_001", "zm_010")}
SMALL = "zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".split()
TENS = "- - twenty thirty forty fifty sixty seventy eighty ninety".split()
DIGITS = "零一二三四五六七八九"
NAMES = "ˈA bˈi sˈi dˈi ˈi ˈɛf ʤˈi ˈAʧ ˈI ʤˈA kˈA ˈɛl ˈɛm ˈɛn ˈO pˈi kjˈu ˈɑɹ ˈɛs tˈi jˈu vˈi dˈʌbəljˌu ˈɛks wˈI zˈi".split()
PUNCT = str.maketrans({"。": ".", "，": ",", "、": ",", "！": "!", "？": "?", "：": ":",
                       "；": ";", "’": "'", "“": '"', "”": '"', "\n": ". ", "…": "..."})


def en_number(v):
    if v < 20:
        return SMALL[v]
    if v < 100:
        return TENS[v // 10] + (" " + SMALL[v % 10] if v % 10 else "")
    for n, unit in ((1000000, "million"), (1000, "thousand"), (100, "hundred")):
        if v >= n:
            return en_number(v//n) + " " + unit + (" " + en_number(v % n) if v % n else "")


def numbers(s, zh):
    def expand(m):
        word = m[0]
        if len(word) > 6 or word.startswith("0") or zh and len(word)>4:
            return "".join(DIGITS[int(c)] for c in word) if zh else " ".join(SMALL[int(c)] for c in word)
        n = int(word)
        if not zh:
            return " " + en_number(n) + " "
        parts = ""
        for idx, c in enumerate(word):
            unit = len(word)-idx-1
            if c == "0":
                if parts and parts[-1] != "零" and int(word[idx:]):
                    parts += "零"
            else:
                parts += ("" if word[0]=="1" and len(word)==2 and idx==0 else DIGITS[int(c)])
                parts += ("", "十", "百", "千")[unit]
        return parts
    s = re.sub(r"(?<=[0-9])[,](?=[0-9]{3}\b)", "", s)
    if zh:
        def digits(word):
            return "".join(DIGITS[int(c)] for c in word)
        s = re.sub(r"(?<!\d)\d{4}(?=年)", lambda m: digits(m[0]), s)
        s = re.sub(r"(?<!\d)([01]?\d|2[0-3]):([0-5]\d)(?![\d:])",
                   lambda m: str(int(m[1]))+"点"+(m[2]+"分" if m[2]!="00" else "整"), s)
        s = re.sub(r"(\d+(?:\.\d+)?)%", r"百分之\1", s)
        s = re.sub(r"(?<=\d)\.(\d+)", lambda m: "点"+digits(m[1]), s)
    s = re.sub(r"(?<=[0-9])[:](?=[0-9])", "点" if zh else " ", s)
    s = re.sub(r"(?<=[0-9])[.](?=[0-9])", "点" if zh else " point ", s)
    if not zh:
        s = s.replace("%", " percent").replace("&", " and ")
    return re.sub(r"[0-9]+", expand, s)


@lru_cache(maxsize=2)
def lexicon(lang):
    src = MANDARIN / "lexicon-zh.txt" if lang == "zh" else TTS / "lexicon-us-en.txt"
    data = {}
    with src.open(encoding="utf-8") as lines:
        for line in lines:
            pieces = line.split()
            if len(pieces) > 1:
                data.setdefault(pieces[0], "".join(pieces[1:]))
    return data


# Supplement proper names and compound words in the bundled reader. The
# values use this engine's US English symbols, not spelling or display IPA.
_READER={"chen":"ʧˈɛn","jo":"ʤˈO","lin":"lˈɪn","nina":"nˈinə",
         "bookshop":"bˈʊkʃˌɑp","hometown":"hˈOmtˌaʊn","lived":"lˈɪvd"}


def _inflected(w, lex):
    for suffix in ("'s", "s", "ed", "ing", "ly"):
        if not w.endswith(suffix):
            continue
        base=w[:-len(suffix)]
        stems=[base]
        if suffix in {"ed","ing"}:
            # release -> released, create -> created. Removing just -ed
            # destroys the dictionary form and used to trigger spelling.
            if base.endswith("i"):
                stems.insert(0,base[:-1]+"y")
            if len(base)>2 and base[-1]==base[-2]:
                stems.append(base[:-1])
            if suffix=="ed" or len(base)<=2:
                stems.insert(0,base+"e")
            else:
                stems.append(base+"e")
        if suffix=="s" and w.endswith("ies"):
            stems.insert(0,w[:-3]+"y")
        if suffix=="s" and w.endswith(("sses","xes","ches","shes","zes")):
            stems.append(w[:-2])
        for key in stems:
            if len(key)<2 or key not in lex:
                continue
            stem=lex[key]
            if suffix in {"'s", "s"}:
                return stem + ("ᵻz" if stem[-1] in "szʃʒʧʤ" else "s" if stem[-1] in "pkftθ" else "z")
            if suffix == "ed":
                return stem + ("ᵻd" if stem[-1] in "td" else "t" if stem[-1] in "pkfsʃʧθ" else "d")
            return stem + ("ɪŋ" if suffix == "ing" else "li")
    return None


def english(word, next_word="", standalone=False):
    lex = lexicon("en")
    w = word.lower()
    if word.isupper() and len(w) > 1 and (w in {"ai", "cpu", "asr", "pdf", "tts", "us", "uk", "ac", "it", "id", "ui", "usb", "hr", "ceo", "api", "tv"} or w not in lex and not (len(w)>4 and (w in _READER or _inflected(w,lex)))):
        return " ".join(NAMES[ord(c)-97] for c in w if "a" <= c <= "z")
    if not standalone:
        vowel = re.match("[aeiou]", next_word, re.I)
        if w == "a":
            return "ə"
        if w == "the":
            return "ði" if vowel else "ðə"
        if w == "to" and next_word and not vowel:
            return "tə"
        if w == "an":
            return "ən"
    if w in lex:
        return lex[w]
    reading=_READER.get(w) or _inflected(w,lex)
    if reading:
        return reading
    # Spell unfamiliar acronyms rather than pretending to know a pronunciation.
    return " ".join(NAMES[ord(c)-97] for c in w if "a" <= c <= "z")


# The bundled lexicon provides word readings and many sandhi forms but
# omits frequent conversational reductions. Keep proper word readings
# ahead of single-character lookups, including short modal verb phrases.
CHAT_READINGS = {
    "谢谢": "ㄒㄝ4ㄒㄝ5", "试试": "ㄕ十4ㄕ十5", "说说": "ㄕ我1ㄕ我5",
    "等等": "ㄉㄥ3ㄉㄥ5", "想想": "ㄒ阳3ㄒ阳5", "得先": "ㄉㄟ3ㄒ言1",
    "得去": "ㄉㄟ3ㄑㄩ4", "我得": "我2ㄉㄟ3", "你得": "ㄋㄧ2ㄉㄟ3",
    "一遍": "ㄧ2ㄅ言4", "一下": "ㄧ2ㄒ压4", "一下子": "ㄧ2ㄒ压4ㄗㄭ5",
    "早上": "ㄗㄠ3ㄕㄤ5", "晚上": "万3ㄕㄤ5", "时候": "ㄕ十2ㄏㄡ5",
    "为什么": "为4ㄕㄣ2ㄇㄜ5", "怎么": "ㄗㄣ3ㄇㄜ5", "明白": "ㄇ应2ㄅㄞ5",
    "麻烦": "ㄇㄚ2ㄈㄢ5", "等一下": "ㄉㄥ3ㄧ2ㄒ压4", "打个": "ㄉㄚ3ㄍㄜ5",
    "听不清": "ㄊ应1ㄅㄨ5ㄑ应1", "听不到": "ㄊ应1ㄅㄨ5ㄉㄠ4",
    "听不见": "ㄊ应1ㄅㄨ5ㄐ言4", "听不懂": "ㄊ应1ㄅㄨ5ㄉ中3",
    "一月": "ㄧ1月4", "十一月": "ㄕ十2ㄧ1月4", "一号": "ㄧ1ㄏㄠ4", "十一号": "ㄕ十2ㄧ1ㄏㄠ4",
}


# A Mandarin clause keeps lexical boundaries and applies tone changes in context.
# The model encodes word joins with "/" (token 7), not an audible silence.
_TALKS = set("""
改乘 乘车 换乘 转乘 公交车 车站 下一班 上一班 早一点 晚一点 九点 一刻 车票 这张 这本 检票口 验票口
出示 改签 改票 另外 收费 发车 用餐 美术馆 对面 还书 图书馆 这辆 下车 第三站 我能 你能 能否 要不要
能不能 需要 能够 帮我 好的 您好 老师 请问 不用 有的 没事 稍等 不客气 不好意思 听到 听见 讲一遍
清楚 说话 声音 电脑 耳机 麦克风 早上 中午 下午 明天 昨天 现在 时间 时候 提前 怎么样 怎么办 什么时候
还有 可以 我们 你们 今天 真的 哪些 那些 增长 五月份 多少 上班 下班 推荐 带走 里面 那个 什么 还有吗
周末 下周 周五 续借 预约 别人 喝茶 打扰 喜欢 加糖 房间 楼层 供应 设计 电影 电影院 说说 举个 项目
团队 吸引 工作 职位 合作 另外 电话 单号 送到 最晚 快递 包裹 预计 一会儿 小时 分钟 一点 一下
""".split())
# Don't infer lexical identity from a lone polyphonic character.
_CN_READINGS = {
    "还书":"ㄏ万2ㄕㄨ1", "还钱":"ㄏ万2ㄑ言2", "还给":"ㄏ万2ㄍㄟ3",
    "还款":"ㄏ万2ㄎ万3", "退还":"ㄊ为4ㄏ万2", "归还":"ㄍ为1ㄏ万2",
    "空置":"ㄎ中4ㄓ十4", "空闲":"ㄎ中4ㄒ言2", "有空":"又3ㄎ中4",
    "一班":"ㄧ4ㄅㄢ1", "一刻":"ㄧ2ㄎㄜ4", "一遍":"ㄧ2ㄅ言4",
    "重来":"ㄔ中2ㄌㄞ2", "重新":"ㄔ中2ㄒ阴1", "重读":"ㄓ中4ㄉㄨ2",
    "还得":"ㄏㄞ2ㄉㄟ3", "还车":"ㄏ万2ㄔㄜ1", "还债":"ㄏ万2ㄓㄞ4",
    "还好":"ㄏㄞ2ㄏㄠ3", "还可以":"ㄏㄞ2ㄎㄜ2ㄧ3", "还要":"ㄏㄞ2要4",
    "还会":"ㄏㄞ2ㄏ为4", "还在":"ㄏㄞ2ㄗㄞ4", "还清":"ㄏ万2ㄑ应1",
    "干吗":"ㄍㄢ4ㄇㄚ2", "好呀":"ㄏㄠ3压5", "别的":"ㄅㄝ2ㄉㄜ5",
    "得上班":"ㄉㄟ3ㄕㄤ4ㄅㄢ1", "得赶":"ㄉㄟ2ㄍㄢ3", "得走":"ㄉㄟ2ㄗㄡ3",
    "得换":"ㄉㄟ3ㄏ万4", "得等":"ㄉㄟ2ㄉㄥ3", "得要":"ㄉㄟ3要4",
    "得看":"ㄉㄟ3ㄎㄢ4", "得买":"ㄉㄟ2ㄇㄞ3", "得说":"ㄉㄟ3ㄕ我1",
    "听得懂":"ㄊ应1ㄉㄜ5ㄉ中3", "听得见":"ㄊ应1ㄉㄜ5ㄐ言4",
    "还没":"ㄏㄞ2ㄇㄟ2", "还是":"ㄏㄞ2ㄕ十5", "还有":"ㄏㄞ2又3",
    "供应":"ㄍ中1应4", "营业":"应2ㄝ4", "月台":"月4ㄊㄞ2",
    "一会儿":"ㄧ2ㄏ为R4", "一点儿":"ㄧ4ㄉ言R3", "这儿":"ㄓㄦ4",
    "还需要":"ㄏㄞ2ㄒㄩ1要4", "听起来":"ㄊ应1ㄑㄧ3ㄌㄞ5",
}
def _mandarin_tokens(text, lex):
    tokens, cursor = [], 0
    while cursor < len(text):
        tail = text[cursor:]
        # Distinguish giving something back from doing something else as well.
        # Do not let "还给" consume the beginning of “还给他打了电话”.
        if tail.startswith("还"):
            if re.match(r"还给(?:了)?(?:我|他|她|你|您|大家|孩子|朋友|同事|老师)(?:们)?(?:打|发|说|讲|写|买|做|看|寄|留|带|点|订|找|提|送|介绍|安排|推荐)", tail):
                tokens.append(("还","ㄏㄞ2")); cursor+=1
                continue
            if (tail.startswith(("还回去","还回来","还不了","还上了")) or
                re.fullmatch(r"还(?:了|吗|呢|吧|啊|呀|的|完|不完|了吗)?",tail) and
                re.search(r"借|书|贷款|欠|钱|车|什么时候|需要|记得|之前|要|先|该|归|偿|得|再|没|尽快|几号|到期|明天",text[:cursor])):
                tokens.append(("还","ㄏ万2")); cursor+=1
                continue
        if tail.startswith("重读") and (re.match(r"重读(?:一|两|三|这本|小学|中学|高中|大学|高三|课文|原著|小说|全文|经典|文章|了|过)",tail)
            or re.search(r"再次|重新|从头|请你|再|决定|想|准备|回去",text[:cursor][-4:])):
            tokens.append(("重读","ㄔ中2ㄉㄨ2")); cursor+=2
            continue
        for n in range(min(7,len(tail)),0,-1):
            w=tail[:n]
            if w in _CN_READINGS or w in CHAT_READINGS or w in lex:
                sound=_CN_READINGS.get(w) or CHAT_READINGS.get(w) or lex[w]
                tokens.append((w,sound)); cursor += n
                break
        else:
            cursor+=1
    return tokens

def _word_joins(tokens):
    # Do not split a multi-character entry in the pronunciation dictionary.
    parts=[];i=0
    while i<len(tokens):
        word,phones=tokens[i]
        step=1
        for n in range(min(4,len(tokens)-i),1,-1):
            chunk=tokens[i:i+n]
            if ''.join(w for w,p in chunk) in _TALKS:
                step=n;phones=''.join(p for w,p in chunk);break
        parts.append(phones)
        i+=step
    return '/'.join(parts)


def chinese(text,mandarin=False):
    lex = lexicon("zh")
    tokens = []
    i = 0
    if mandarin:
        tokens=_mandarin_tokens(text,lex)
    while not mandarin and i < len(text):
        for n in range(min(6, len(text)-i), 0, -1):
            word = text[i:i+n]
            if word in CHAT_READINGS or word in lex:
                tokens.append((word, CHAT_READINGS.get(word) or lex[word]))
                i += n
                break
        else:
            i += 1
    phrase = ""
    for i, (word, phones) in enumerate(tokens):
        if i+1 < len(tokens):
            following, sound = tokens[i+1]
            tone = re.search("[1-5]", sound)
            tone = tone[0] if tone else ""
            if word in {"不", "一"} and i and tokens[i-1][0] == following:
                phones = phones[:-1]+"5"
            elif word == "不" and tone == "4":
                phones = phones[:-1]+"2"
            elif (word == "一" and tone and tone in "1234" and following[0] not in DIGITS+"十百千万年"
                  and not (i and tokens[i-1][0][-1] in "第十百千万"+DIGITS)):
                phones = phones[:-1]+("2" if tone == "4" else "4")
        if mandarin:tokens[i]=(word,phones)
        phrase += phones
    if mandarin:phrase=_word_joins(tokens)
    # Respect the lexical tones already supplied. Apply remaining third
    # tone sandhi without spanning punctuation.
    return re.sub(r"3([^1-5]{1,4}3)+", _third_tones, phrase)


def _third_tones(match):
    # A chain of three or more dipping tones is grouped into feet,
    # avoiding an artificial run of consecutive rising tones.
    syllables = match[0].split("3")[:-1]
    return "".join(p+("2" if (len(syllables)-i)%2==0 else "3") for i,p in enumerate(syllables))


def phrasing(match):
    # Some translation models omit commas. Restrict synthetic pauses to
    # long, unpunctuated clauses with clear conversational boundaries.
    clause = match[0]
    clause = re.sub(r"^(请问|不好意思|我想问一下|麻烦问一下|请稍等一下)(?=.{7})", r"\1, ", clause)
    return re.sub(r"([\u3400-\u9fff]{6,}?)(?=(?:然后|不过|但是|所以|因为|要不然|你能不能|你能再).{3})", r"\1, ", clause)


def phonemes(text, lang):
    cn = lang in CN
    text = unicodedata.normalize("NFKC", text).translate(PUNCT)
    if cn:
        text = cn_locale(text, "zh")
        text = re.sub(r"[\u3400-\u9fff]{10,}", phrasing, text)
    text = numbers(text, cn)
    # Keep café, résumé and other accented Latin tokens intact.
    text = re.sub(r"[À-ÖØ-öø-ÿ]",lambda m:unicodedata.normalize("NFD",m[0])[0],text)
    words = re.findall(r"[a-zA-Z]+(?:'[a-zA-Z]+)*|[\u3400-\u9fff]+|[.!?,:;]+", text)
    out = ""
    for i, word in enumerate(words):
        if word[0] in ".,!?:;":
            if out and out[-1] not in ".,!?:;":
                out += word[-1]
            continue
        if "㐀" <= word[0] <= "鿿":
            token = chinese(word,cn)
        elif cn and not (TTS/"lexicon-us-en.txt").is_file():
            # The Mandarin-only install must be self contained. Spell an embedded
            # acronym instead of requiring the English voice to be downloaded.
            token = " ".join(NAMES[ord(c)-97] for c in word.lower() if "a" <= c <= "z")
        else:
            token = english(word, words[i+1] if i+1<len(words) else "", len(words)==1)
        if token:
            out += (" " if out else "") + token
    if cn and out and out[-1] not in ".?!,;:":
        out += "?" if text.rstrip().endswith(("吗", "么", "呢")) else "."
    return out.strip()


@lru_cache(maxsize=2)
def load_voice(lang):
    folder = MANDARIN if lang == "zh" else TTS
    vocab = json.loads((folder / "tokenizer.json").read_text(encoding="utf-8"))["model"]["vocab"]
    # Only the sender owns this short-lived session. On machines with
    # headroom, reuse the scratch buffers across consecutive phone phrases.
    reuse = os.environ.get("YISHI_TALK_REUSE") == "1"
    return network(folder / "onnx" / "model_quantized.onnx", 4, reuse=reuse), vocab


@lru_cache(maxsize=4)
def styles(name):
    return np.fromfile((MANDARIN if name.startswith("z") else TTS) / "voices" / (name + ".bin"), dtype="<f4").reshape(-1, 256)


def _smooth_zh(raw, speed, soft_gap):
    # Compress excessive model-internal holds between syllables, leaving
    # closures, short breaths and onset/release noise intact.
    hop=120
    if raw.size<hop*40:return raw
    power=np.mean(raw[:raw.size//hop*hop].reshape(-1,hop)**2,axis=1)
    transitions=np.diff(np.r_[False,power<.005**2,False].astype(np.int8))
    parts=[];last=0
    fade=np.linspace(0,1,2*hop,dtype=np.float32)
    for start,end in zip(np.flatnonzero(transitions==1),np.flatnonzero(transitions==-1)):
        gap=end-start
        if start<5 or end>=power.size-5:continue
        target=int((26 if soft_gap else 14)/speed**.55+.06*gap)
        if gap<max(26,target+3):continue
        left=(start+max(4,target//2-2))*hop
        right=left+(gap-target)*hop
        parts.extend((raw[last:left],raw[left:left+fade.size]*(1.-fade)+raw[right:right+fade.size]*fade))
        last=right+fade.size
    if not parts:return raw
    return np.concatenate(parts+[raw[last:]])

def _trim_part(wave):
    keep=np.flatnonzero(np.abs(wave)>.004)
    if not keep.size:return np.empty(0,dtype=np.float32)
    y=wave[max(0,int(keep[0])-600):int(keep[-1])+865].copy()
    n=min(100,len(y)//4)
    if n:
        y[:n]*=np.linspace(0,1,n,dtype=np.float32)
        y[-n:]*=np.linspace(1,0,n,dtype=np.float32)
    return y

_REPLY=re.compile(r"^(不用了|不用|不必|不客气|不要紧|没事|没问题|可以|好的|好啊|好呀|好吧|好|行|行啊|当然|没错|不是|是的|是啊|有的|没有|对|对的|对啊|嗯|谢谢|您好|你好|稍等|请稍等|抱歉|对不起|不好意思|打扰一下|请问)([，,。.!！?？])(?=.{3,})")
def _phrases(text):
    # A short reply needs its own intonation. In Mandarin omitting the break in
    # "不用，到…" would attach the negation to the following instructions.
    text=text.strip()
    first=_REPLY.match(text)
    if first:
        yield first.group(1)+('？' if first.group(2) in '？?' else '。'), 110 if first.group(2) in '，,' else 155
        text=text[first.end():].lstrip()
    start=0
    for hit in re.finditer(r'[。！？!?；;]+|(?<!\d)\.(?!\d)|[，,、]',text):
        end=hit.end()
        if end<=start or not text[end:].strip():continue
        strong=hit[0][0] not in '，,、'
        if end-start>=(4 if strong else 7) and len(text)-end>=3:
            yield text[start:end].strip(), 185 if strong else 98
            start=end
    if text[start:].strip():yield text[start:].strip(),0

# 24 kHz PCM. Match similar waveform cycles before crossfading overlapping
# frames, so slower/faster practice changes duration without detuning tones.
def _practice_tempo(raw, speed):
    if abs(speed-1.)<.001:return raw.copy()
    hop=552
    if len(raw)<hop*3:return raw.copy()
    total=round(len(raw)/speed)
    win=hop*2;reach=272
    extra=np.zeros(2*win,dtype=np.float32)
    x=np.concatenate([raw,extra])
    out=np.zeros(total+2*win,dtype=np.float32)
    out[:win]=x[:win]
    fade=(.5-.5*np.cos(np.linspace(0,np.pi,hop,dtype=np.float32)))
    src=0
    for pos in range(hop,total,hop):
        anchor=round(pos*speed)
        lo=max(0,src+hop//6,anchor-reach)
        hi=min(len(x)-win,anchor+reach)
        if lo>hi:break
        ref=out[pos:pos+hop]
        piece=x[lo:hi+hop]
        ref_energy=np.dot(ref,ref)
        if ref_energy<.00025:
            src=min(hi,max(lo,anchor))
        else:
            prefix=np.empty(len(piece)+1,dtype=np.float64);prefix[0]=0
            np.cumsum(piece*piece,dtype=np.float64,out=prefix[1:])
            denom=prefix[hop:]-prefix[:-hop]+ref_energy+.00001
            corr=2*np.correlate(piece,ref,mode="valid")/denom
            corr-=.035*((np.arange(lo,hi+1)-anchor)/reach)**2
            src=lo+int(np.argmax(corr))
        out[pos:pos+hop]=ref*(1.-fade)+x[src:src+hop]*fade
        out[pos+hop:pos+win]=x[src+hop:src+win]
    out=out[:total]
    out[-180:]*=np.linspace(1.,0.,180,dtype=np.float32)
    return out


@lru_cache(maxsize=2)
def _practice_index(folder, stamp):
    path=folder/"lines.json"
    with path.open(encoding="utf-8") as stream:return json.load(stream)


def _practice_line(text, speaker, speed, exact=False):
    folder=MANDARIN/"dialogue"
    if not (folder/"lines.json").is_file():return None
    key=cn_locale(unicodedata.normalize("NFKC",text.strip()),"zh")
    item=_practice_index(folder, (folder/"lines.json").stat().st_mtime_ns).get(key)
    if item is None or (exact and speaker>=len(item)):return None
    first,frames=item[speaker if speaker<len(item) else speaker%2]
    if first<0 or not 4800<=frames<=24000*20:raise ValueError("Invalid spoken lesson")
    with (folder/"takes.pcm").open("rb") as stream:
        stream.seek(first*2)
        buf=stream.read(frames*2)
    if len(buf)!=frames*2:raise ValueError("Incomplete spoken lesson")
    raw=np.frombuffer(buf,dtype="<i2").astype(np.float32)/32768
    return render_pcm(_practice_tempo(raw,speed),24000)

def _render_mandarin(text,speaker,speed,basic=False):
    sample=None if basic else _practice_line(text,speaker,speed)
    if sample is not None:return sample
    speaker=speaker%2
    session,vocab=load_voice("zh");bank=styles(SPEAKERS["zh"][speaker])
    rendered=[];previous=0;total=0
    for phrase,rest in _phrases(text):
        phones=phonemes(phrase,"zh")
        if not phones:continue
        while phones:
            k=len(phones)
            if k>294:
                ends=[i+1 for i in range(62,280) if phones[i] in '.!?;:,']
                cuts=[i+1 for i in range(128,280) if phones[i] in '/ ']
                k=(ends or cuts or [i+1 for i in range(240,280) if phones[i] in "12345"] or [270])[-1]
            chunk,phones=phones[:k].strip('/ '),phones[k:].strip('/ ')
            ids=[vocab[c] for c in chunk if c in vocab]
            if not ids:continue
            total+=len(ids)
            if total>1700 or len(rendered)>60:raise ValueError("Voice input too long")
            style=bank[len(ids)-1:len(ids)].copy()
            rate=min(1.5,speed*(1.045 if len(ids)>18 else 1.01))
            if len(ids)>18:
                style[:,128:]=.64*style[:,128:]+.36*bank[0,128:]
            values={"input_ids":np.array([[0]+ids+[0]],np.int64),"style":style,"speed":np.array([rate],np.float32)}
            y=session.run(None,values)[0].ravel()
            if y.size>24000*39 or not np.isfinite(y).all():raise ValueError("Audio out of range")
            y=_trim_part(_smooth_zh(y,speed,any(s in chunk[:-1] for s in ',:;!?')))
            if not y.size:continue
            if rendered:
                rendered.append(np.zeros(round(previous*24/speed**.6),dtype=np.float32))
            rendered.append(y)
            previous=rest if not phones else 92
    if not rendered:raise ValueError("No pronounceable text")
    raw=np.concatenate(rendered)
    raw*=.86/max(.45,np.max(np.abs(raw)))
    return render_pcm(raw,24000)


def synthesize(text, lang, speaker, speed, basic=False):
    lang = "zh" if lang in CN else lang
    if lang not in SPEAKERS or len(text) > 480 or speaker not in ((0,1,2,3) if lang=="zh" else (0,1)) or not .65 <= speed <= 1.5:
        raise ValueError("Invalid voice request")
    if lang=="zh":
        return _render_mandarin(text,speaker,speed,basic)
    phones = phonemes(text, lang)
    if not phones or len(phones) > 1300:
        raise ValueError("No pronounceable text or too long")
    speaker_bank = styles(SPEAKERS[lang][int(speaker)])
    session, vocab = load_voice(lang)
    parts = []
    while phones:
        cut = len(phones)
        if cut>301:
            ends = [i+1 for i in range(52, 289) if phones[i] in ".!?,;:"]
            boundary = max([i+1 for i in range(124, 285) if phones[i] in " 12345"] or [266])
            cut = ends[-1] if ends else boundary
        chunk, phones = phones[:cut].strip(), phones[cut:].strip()
        ids = [vocab[c] for c in chunk if c in vocab]
        if not ids:
            continue
        style = speaker_bank[len(ids)-1:len(ids)].copy()
        values = {"input_ids": np.array([[0] + ids + [0]], np.int64),
                  "style": style,
                  "speed": np.array([speed], np.float32)}
        wave = session.run(None, values)[0].ravel()
        if len(wave)>24000*39:raise ValueError("Speech chunk too long")
        parts.append(wave)
    if not parts:
        raise ValueError("No samples")
    raw = np.concatenate(parts)
    if not np.isfinite(raw).all() or raw.size > 24000*76:
        raise ValueError("Audio out of range")
    # A little headroom for hardware mixers. Mono, 24 kHz PCM.
    raw *= .87/max(.45, np.max(np.abs(raw)))
    return render_pcm(raw, 24000)
