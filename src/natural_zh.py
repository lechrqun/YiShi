# SPDX-License-Identifier: GPL-3.0-only
# Copyright (C) 2026 YiShi contributors
"""Optional local character speech. This process receives text, never microphone audio.
Only fixed synthetic CustomVoice presets can be requested. No ref-audio API.
"""
import ctypes as c
import hashlib
import os
from pathlib import Path
import re
from functools import lru_cache
import unicodedata
import numpy as np

from translate import assets, cn_locale
from voice import render_pcm
from say import _practice_tempo, _practice_line

ROOT = assets("voice-zh-plus") / "natural"
RUNTIME = "libqwen.dll"
MODEL = "qwen-talker-1.7b-customvoice-Q4_K_M.gguf"
CODEC = "qwen-tokenizer-12hz-Q8_0.gguf"
FILES = {
    RUNTIME: "58482439600893e7ca16e6c57afd1e28778917a120825d0c2c0c26c9037e9275",
    MODEL: "cc328834a631bc08bf9f43e62fa23f8a1383d9b429864ce6690cfb172077fc4a",
    CODEC: "1883beeed99348fc35e23dd225e9082f93f6f8c109330a33d935baa8acdbfd94",
}
CAST = (
    (b"vivian", "用自然流畅的标准普通话，年轻、温柔的女声，像在日常交谈，礼貌轻松。", 89),
    (b"dylan", "用自然的普通话接话，温和利落，口语化。", 722),
    (b"serena", "语速稍快，标准普通话，语气自然、清楚，像在跟对方说话。", 202),
    (b"uncle_fu", "用标准普通话，成熟温和的男声，清晰自然，日常交谈的口吻，语速适中。", 409),
    (b"ryan", "", 11),
    (b"aiden", "", 16),
    # Dedicated mature delivery for scripted dialogue. Ordinary Xiaohe and
    # the four-person fixed lesson bank use their existing voice selections.
    (b"vivian", "用四十五岁左右的成熟女声说话，声音温暖，有厚度，音调偏低，自然流畅地说标准普通话。", 89),
)
# Mandarin only. Keep the English and other language presets untouched.
# The soft instruction can occasionally stretch a line into separate syllables.
# Use the same speaker, seed and speaking style with less emphasis on softness
# only if that happens. Do not substitute another speaker.
_XIAOHE = "请以温柔轻盈的年轻女声，轻声、清晰自然地朗读下面这句话。语速正常，亲切柔和，语调平稳。"
_XIAOHE_EVEN = _XIAOHE.replace("轻声、", "")
LOCALES = {"zh":b"chinese","zt":b"chinese","en":b"english","ja":b"japanese","ko":b"korean",
           "fr":b"french","de":b"german","es":b"spanish","it":b"italian","pt":b"portuguese","ru":b"russian"}
I, P, B, F, S = c.c_int, c.c_void_p, c.c_bool, c.c_float, c.c_char_p


class Init(c.Structure):
    _fields_ = [("abi", I), ("model", S), ("codec", S), ("fa", B), ("clamp", B), ("batch", I),
                ("codec_sec", F), ("device", S)]


class Audio(c.Structure):
    _fields_ = [("data", c.POINTER(F)), ("n", I), ("sr", I), ("nch", I)]


class Params(c.Structure):
    _fields_ = [("abi", I), ("text", S), ("lang", S), ("instructions", S), ("speaker", S),
                ("no_audio", P), ("samples", I), ("no_prompt", S), ("seed", c.c_int64),
                ("maximum", I), ("temperature", F), ("top_k", I), ("top_p", F),
                ("repetition_penalty", F), ("subtemperature", F), ("subtop_k", I),
                ("subtop_p", F), ("dir", S), ("cancel", P), ("cancel_user", P),
                ("onchunk", P), ("chunk_user", P), ("unused", P), ("dim", I),
                ("codes", P), ("frames", I)]


# The adapter bridge and backends are linked statically; never load a plugin
# from PATH. The optional voice models remain in the verified resource store.
BACKENDS = {
    "vulkan":"d14b681cba7046a94fb4f54559642b2b1eb430ec7a4befb03a9c1855212433ac",
    "cpu":"d6ee85c90622835a0153e7bcf325d303b658b85e378e8b2f52c963b21cc8b0ca",
}
_device = ""
def _module(kind):
    p=Path(__file__).resolve().with_name("yishi-"+kind+".dll")
    if not p.is_file() or p.is_symlink():raise FileNotFoundError(kind)
    with p.open("rb") as src:
        if hashlib.file_digest(src,"sha256").hexdigest()!=BACKENDS[kind]:
            raise ValueError("Wrong accelerator build")
    return c.CDLL(str(p),winmode=0x800)


def adapters(so):
    get = so.yishi_adapter
    get.argtypes = [I,S,S,c.POINTER(c.c_size_t),c.POINTER(c.c_size_t)]
    get.restype=I
    for i in range(32):
        key,label=c.create_string_buffer(32),c.create_string_buffer(256)
        free,total=c.c_size_t(),c.c_size_t()
        kind=get(i,key,label,c.byref(free),c.byref(total))
        if kind<0:break
        if kind:yield key.value,label.value.decode('utf8','replace'),kind,free.value>>20,total.value>>20


def nvidia_free():
    # Query the driver, not just the per-process Vulkan heap budget.
    try:
        m=c.WinDLL("nvml.dll",winmode=0x800)
        if m.nvmlInit_v2()!=0:return {}
        info={}
        try:
            n=c.c_uint()
            if m.nvmlDeviceGetCount_v2(c.byref(n))!=0:return {}
            for i in range(min(16,n.value)):
                h=P()
                buf=c.create_string_buffer(256)
                counts=(c.c_uint64*3)()
                if (m.nvmlDeviceGetHandleByIndex_v2(i,c.byref(h))==0 and
                    m.nvmlDeviceGetName(h,buf,256)==0 and
                    m.nvmlDeviceGetMemoryInfo(h,c.byref(counts))==0):
                    label=buf.value.decode("utf-8","replace")
                    info[label]=min(info.get(label,1<<30),counts[1]>>20)
        finally:
            m.nvmlShutdown()
        return info
    except (OSError,AttributeError):
        return {}


def pick_adapter(devices,free_by_name):
    usable=[]
    for key,label,kind,free,total in devices:
        if kind!=1 or total<2900:continue
        # A Vulkan budget can reflect only the current process on Windows.
        # Leave a larger reserve where the independent driver reading is absent.
        free=min(free,free_by_name.get(label,free))
        if free < (2400 if label in free_by_name else 3000):continue
        if not re.fullmatch(rb"Vulkan\d{1,2}",key):continue
        usable.append((free,total,key,label))
    return max(usable)[2:] if usable else None


def _backend():
    mode=os.environ.get("YISHI_CAST","cpu")
    if mode in ("auto","gpu-only","gpu-call"):
        try:
            so=_module("vulkan")
            devices=list(adapters(so))
            driver=nvidia_free() if any("NVIDIA" in x[1] for x in devices) else {}
            if mode=="gpu-call":
                # Low-system-memory exception only when dedicated VRAM has ample space.
                # Require independent verification on NVIDIA, never fall back to host RAM.
                devices=[d for d in devices if d[2]==1 and d[4]>=4096 and
                         min(d[3],driver.get(d[1],0 if "NVIDIA" in d[1] else d[3]))>=3200]
            selected=pick_adapter(devices,driver)
            if selected:return so,selected[0],selected[1]
        except (OSError,ValueError,AttributeError):
            pass
        if mode in ("gpu-only","gpu-call"):raise MemoryError("Low system memory and no suitable GPU")
    try:
        so=_module("cpu")
    except (OSError,ValueError):
        so=c.CDLL(str(ROOT/RUNTIME),winmode=0x800)
    return so,b"CPU","CPU"


def _checked_library():
    features = np._core._multiarray_umath.__cpu_features__
    if not all(features.get(f) for f in ("SSE42", "AVX2", "BMI2", "F16C", "FMA3")):
        raise RuntimeError("CPU does not support this optional engine")
    if ROOT.is_symlink() or ROOT.is_junction():
        raise RuntimeError("Invalid model folder")
    for filename, expected in FILES.items():
        path = ROOT / filename
        if not path.is_file() or path.is_symlink():
            raise FileNotFoundError(filename)
        with path.open("rb") as f:
            if hashlib.file_digest(f, "sha256").hexdigest() != expected:
                raise ValueError("Changed optional engine file")
    # Absolute path; the statically linked backend needs only Windows system libraries.
    lib,device,label = _backend()
    for name, result, args in (
        ("init_default_params", None, [c.POINTER(Init)]),
        ("init", P, [c.POINTER(Init)]), ("free", None, [P]),
        ("tts_default_params", None, [c.POINTER(Params)]),
        ("synthesize", I, [P, c.POINTER(Params), c.POINTER(Audio)]),
        ("audio_free", None, [c.POINTER(Audio)]),
    ):
        fn = getattr(lib, "qt_" + name)
        fn.argtypes, fn.restype = args, result
    return lib,device,label


# This process serves serial playback requests only. Retain the model, not
# previous utterances. Closing the panel or cancelling shuts down the worker.
_current = None


class CastUtteranceError(ValueError):
    """The request finished, but this utterance has no usable take."""


class CastGpuError(OSError):
    """Only an explicit Vulkan backend failure may trigger CPU recovery."""


def _open_voice():
    global _current,_device
    if _current is not None:
        return _current
    so,device,label = _checked_library()
    cfg = Init()
    so.qt_init_default_params(c.byref(cfg))
    if cfg.abi != 6:
        raise RuntimeError("Incompatible local engine")
    cfg.model, cfg.codec = (str(ROOT / fn).encode("utf-8") for fn in (MODEL, CODEC))
    cfg.device = device
    try:
        q = so.qt_init(c.byref(cfg))
    except OSError as exc:
        if device != b"CPU":
            raise CastGpuError() from exc
        raise
    if not q:
        if device != b"CPU":
            raise CastGpuError()
        raise OSError("Unable to initialize the optional engine")
    _device = label
    _current = (so, q)
    return _current


# Subtle, consistent delivery for built-in dialogues only. User-selected
# voices in Quick Read and in live calls retain their existing presets.
_LESSON_TONES = {
    1: "用自然流畅的标准普通话，成熟男声，中低音，声音温和清晰，字句清晰，像在日常交谈。",
    6: "用自然流畅的标准普通话，成熟女声，中低音，声音温暖厚实，字句清晰，像在日常交谈。",
    2: "用清晰自然的标准普通话说话，年轻女声，明朗而亲切，语调平稳，语速正常。",
    3: "用标准普通话，成熟稳重的男中音，声音自然、流畅、亲切，语速正常，平实地讲述。",
}

# A take changes only the sampler start, never the cast or its direction.
# Keys match the same normalized text in full playback and single-line review.
# These are local performance notes, not recordings. No reference audio needed.
_LESSON_TAKES = {
    (6, "有一张是我女儿的。她要去大学面试，刚收到通知说时间提前了。"): 95,
    (6, "太好了。新车次还在原来那个站台出发吗？"): 95,
    (6, "好，我去告诉女儿。她还在咖啡馆看行李。"): 95,
    (1, "明白了。二十分钟后有一趟直达车，不过只剩两个不同车厢的座位。"): 95,
    (1, "可以，但得在利兹换乘，两班车只隔七分钟。"): 202,
    (1, "你的票免改签费，只要补差价，两个人一共八英镑。"): 95,
    (1, "等一下。刚好有人退了六号车厢后排的两个座位，我现在就订。"): 11,
    (1, "不是，要去九号站台。坐书店后面的电梯，上去右转。"): 202,
    (1, "时间还很充裕。拿好车票，代我祝她面试顺利。"): 56,
    (1, "那边有一个很像，提手是黑色的。我没敢打开。"): 73,
    (1, "是的，但我们当时以为加一段简短的引导就能解决。"): 73,
    (1, "餐厅九点就关门了。港口附近一般有辆餐车，不过周二不来。"): 73,
    (1, "我母亲说包裹可能挺沉的。入口附近有停车的地方吗？"): 73,
}
_LESSON_TAKES = {(a,unicodedata.normalize("NFKC",t)):s for (a,t),s in _LESSON_TAKES.items()}

# Median register and broad spectral balance of voiced frames in the original
# house cast. Static per actor, independent of play order or previous speakers.
# One gentle adjustment per turn keeps tones, emphasis and breath timing intact.
_LESSON_COLOUR = {
    0: (214., (-.8, -11., -13., -18.7, -23., -24.)),
    1: (122., (-3., -4.2, -9.6, -14.8, -18.4, -24.)),
    2: (248., (-1.5, -8.4, -9.4, -16.2, -21., -20.)),
    3: (125., (-1.7, -6.4, -12.4, -15.1, -16., -25.)),
    6: (204., (-2.4, -6., -9., -15.5, -19.8, -23.5)),
}

def _register(raw, ratio):
    """Windowed sinc at 24 kHz. The existing tempo pass restores duration."""
    k = np.arange(-11,13)
    t = k[None,:] - np.arange(256)[:,None]/256.
    window = .42 + .5*np.cos(np.pi*t/12.) + .08*np.cos(np.pi*t/6.)
    fir = window * np.sinc(t * (.96/max(1.,ratio)))
    fir = (fir/fir.sum(axis=1,keepdims=True)).astype(np.float32)
    samples = np.lib.stride_tricks.sliding_window_view(np.pad(raw,(11,13)),24)
    out = np.empty(round(len(raw)/ratio),dtype=np.float32)
    for start in range(0,len(out),4096):
        stop = min(start+4096,len(out))
        q = np.rint(np.arange(start,stop)*ratio*256).astype(np.int64)
        out[start:stop] = np.einsum("ij,ij->i",samples[q>>8],fir[q&255])
    return out

def _match_turn(raw, actor, speed):
    if actor not in _LESSON_COLOUR or len(raw)<14400:
        return raw,speed
    center,target = _LESSON_COLOUR[actor]
    # Limit working memory even for longer narration. Disregard unvoiced
    # consonants and silence, which vary strongly with the words being spoken.
    frames = np.lib.stride_tricks.sliding_window_view(raw,1200)[::max(480,len(raw)//112)]
    x = (frames-frames.mean(axis=1,keepdims=True))*np.hanning(1200)
    f = np.fft.rfftfreq(2048,1./24000)
    power = np.abs(np.fft.rfft(x,2048))**2
    ac = np.fft.irfft(power*((f>70)&(f<1600)))
    lag = np.arange(70,209) if actor in (0,2,6) else np.arange(104,316)
    corr = ac[:,lag]/np.maximum(ac[:,:1],1.e-10)
    corr = np.where((ac[:,lag]>ac[:,lag-1])&(ac[:,lag]>ac[:,lag+1]),corr,0.)
    peak = corr.max(axis=1)
    mask = (peak>.48)&(ac[:,0]>.05*np.percentile(ac[:,0],90))
    if mask.sum()<14:
        return raw,speed
    period = lag[(corr>=.9*peak[:,None]).argmax(axis=1)[mask]]
    register = np.median(24000./period)
    energy = power[mask]
    reference = np.maximum(1.e-10,energy[:,(f>=90)&(f<4100)].sum(axis=1))
    bands = (80,360,700,1350,2450,4250,7400)
    levels = [10*np.log10(max(1.e-8,np.mean(energy[:,(f>=a)&(f<b)].sum(axis=1)/reference)))
              for a,b in zip(bands,bands[1:])]
    # Smooth, bounded EQ. No frame-by-frame gain, pitch snapping or voice mixing.
    delta = np.asarray(target)-levels
    gain = np.clip((delta-np.mean(delta))*.62,-2.6,2.6)
    gain[-1] *= .55
    shape = np.interp(f,(0,200,500,960,1800,3200,5600,9000,12000),np.r_[0.,gain,0.,0.])
    impulse = np.fft.fftshift(np.fft.irfft(10.**(shape/20.)))[896:1153]*np.hanning(257)
    adjusted = np.convolve(raw,impulse.astype(np.float32),"same")
    # Keep small shifts in emotional register. Even an unusually high/low
    # sentence moves by less than a semitone, uniformly across the whole turn.
    error = np.log(center/register)
    ratio = float(np.clip(np.exp(.68*(error-np.clip(error,-.04,.04))),.948,1.045))
    if abs(ratio-1.)>.008:
        adjusted = _register(adjusted,ratio)
        speed /= ratio
    return adjusted,speed

def _take(so, q, p, audio, floor):
    try:
        status = so.qt_synthesize(q, c.byref(p), c.byref(audio))
    except OSError as exc:
        if _device and _device != "CPU":
            raise CastGpuError() from exc
        raise
    # A rejected generation or a clipped take does not prove device loss.
    if status or audio.sr != 24000 or audio.nch != 1 or not audio.data:
        return None
    if not floor <= audio.n < (p.maximum-1)*1920:
        return None
    raw = np.ctypeslib.as_array(audio.data, shape=(audio.n,)).copy()
    return raw if np.isfinite(raw).all() and np.max(np.abs(raw)) >= .01 else None


def _speak(text, speaker, lang="zh", lesson=False, digit=False):
    so, q = _open_voice()
    p, audio = Params(), Audio()
    try:
        so.qt_tts_default_params(c.byref(p))
        if p.abi != 6:
            raise RuntimeError("Incompatible local speech parameters")
        voice, prompt, seed = CAST[speaker]
        xiaohe = speaker == 0 and lang in ("zh", "zt")
        mature = speaker == 6
        directed = lesson and lang in ("zh", "zt") and speaker in _LESSON_TONES
        if directed:
            prompt = _LESSON_TONES[speaker]
            seed = _LESSON_TAKES.get((speaker,text),33 if speaker in (1,6) else 73)
        steady = xiaohe or mature or directed
        if xiaohe:
            prompt, seed = _XIAOHE, 73
        p.text, p.lang, p.speaker = text.encode(), LOCALES[lang], voice
        if lang not in ("zh", "zt"):
            prompt = "Speak naturally, clearly and conversationally in " + p.lang.decode().capitalize() + "."
        if mature and lang == "en":
            prompt = "Speak conversational English in a mature woman's warm, steady lower register. Clear, natural pacing."
        if digit:
            prompt="Say the English digit clearly, once, in a natural voice."
            steady=True
        p.instructions, p.seed = prompt.encode(), seed
        # Count spoken units, not bytes. Give numerals and short replies extra time.
        units = len(re.findall(r"[\u3040-\u9fff\uac00-\ud7af\d]|[^\W\d_]+", text)) if lang not in ("zh","zt","ja","ko") else len(re.findall(r"[\u3040-\u9fff\uac00-\ud7af\d]|[a-zA-Z]+",text))
        floor = max(5000, int(24000*units*(.108 if lang in ("zh","zt","ja","ko") else .143)))
        p.maximum = min(242, max(54, int(5.4 * units) + 38 + len(re.findall(r"\d",text))*3, int(len(text)*1.45)+32))
        if digit:
            p.maximum=21
        p.temperature, p.subtemperature = (.43, .54) if steady else (.70, .75)
        if digit:
            p.temperature,p.subtemperature=.30,.40
        if directed and speaker in (1,6):
            p.temperature,p.subtemperature = (.35,.43) if speaker==6 else (.37,.45)
        raw = _take(so, q, p, audio, floor)
        if raw is None:
            # At most two takes per phrase, including empty samples and digits.
            so.qt_audio_free(c.byref(audio))
            audio = Audio()
            p.seed = seed+1
            p.temperature, p.subtemperature = (.45, .56) if steady else (.62, .68)
            if digit:
                p.text=text.rstrip(".").encode()+b"!"
                p.instructions=b"Speak naturally, clearly and conversationally in English."
                p.temperature,p.subtemperature=.34,.44
                p.seed=73
            raw = _take(so, q, p, audio, floor)
        if raw is None:
            raise CastUtteranceError("Incomplete short utterance")
        if (xiaohe and 14 <= units <= 32 and audio.n > units * 24000 * .445
                and not re.search(r"[0-9A-Za-z…]",text) and p.seed == seed):
            # Ignore unusual readings of dates, initials and deliberate ellipses.
            # Retain the first valid take if the alternate is clipped or empty.
            so.qt_audio_free(c.byref(audio))
            audio = Audio()
            p.instructions = _XIAOHE_EVEN.encode()
            even = _take(so, q, p, audio, max(floor, units * 24000 * .145))
            if even is not None and len(even) < len(raw):
                raw = even
        return _soft_breaks(raw) if steady and "…" not in text else raw
    finally:
        so.qt_audio_free(c.byref(audio))



def _soft_breaks(raw):
    """Shorten only the quiet middle of long pauses. Keep breaths and cadence."""
    block = 240  # 10 ms at the model's native 24 kHz
    count = len(raw)//block
    if count < 52:
        return raw
    frames = raw[:count*block].reshape(count,block)
    silent = np.max(np.abs(frames),axis=1) < .005
    edges = np.flatnonzero(np.diff(np.r_[False,silent,False])).reshape(-1,2)
    at, pieces, fade = 0, [], 120
    for start,end in edges:
        if start == 0 or end == count or end-start <= 48:
            continue
        # Soft knee from 480 to 540 ms. No pitch or rate conversion.
        keep = min(54,48+(end-start-48)//6)
        left = (start+keep//2)*block
        right = (end-(keep-keep//2))*block
        mix = np.linspace(0,1,fade,dtype=np.float32)
        pieces.extend((raw[at:left], raw[left:left+fade]*(1-mix)+raw[right:right+fade]*mix))
        at = right+fade
    if not pieces:
        return raw
    pieces.append(raw[at:])
    return np.concatenate(pieces)


def _clock(match):
    def spoken(n):
        digits="零一二三四五六七八九"
        if n<10:return digits[n]
        return ("" if n<20 else digits[n//10])+"十"+(digits[n%10] if n%10 else "")
    h,m=map(int,match.groups())
    return spoken(h)+"点"+(("零" if m<10 else "")+spoken(m)+"分" if m else "整")


# Cache only the finite set of individual English digit sounds, never
# messages, codes or a recording. The worker releases them with the model.
@lru_cache(maxsize=60)
def _digit_clip(speaker, word):
    wave=_speak(word.capitalize()+".",speaker,"en",digit=True)
    active=np.flatnonzero(np.abs(wave)>.007)
    if not len(active):raise CastUtteranceError("Empty numeral")
    wave=wave[max(0,int(active[0])-650):int(active[-1])+1000].copy()
    wave*=min(.87/np.max(np.abs(wave)),.11/max(.001,np.sqrt(np.mean(wave*wave))))
    fade=min(128,len(wave)//4)
    wave[:fade]*=np.linspace(0,1,fade,dtype=np.float32)
    wave[-fade:]*=np.linspace(1,0,fade,dtype=np.float32)
    return wave


def practice(text, speaker, speed, lang="zh", may_load=True, lesson=False, call_voice=False):
    allowed = speaker in range(6 if lang=="en" else 4) or (speaker==6 and lang in ("zh","zt","en"))
    if lang not in LOCALES or not allowed or not .65 <= speed <= 1.5 or not isinstance(text, str):
        raise CastUtteranceError("Invalid character settings")
    text = text.strip()
    if not 1 <= len(text) <= 144 or not any(c.isalnum() for c in text):
        raise CastUtteranceError("No readable words")
    if lang in ("zh","zt"):
        # Exact dialogue takes preserve the original fixed cast and intonation.
        result = _practice_line(text, speaker, speed, exact=True) if speaker < 4 else None
        if result is not None:
            return result
        text = cn_locale(unicodedata.normalize("NFKC",text), "zh")
        text = re.sub(r"(?<![\d:])([01]?\d|2[0-3]):([0-5]\d)(?![\d:])",_clock,text)
    if _current is None and not may_load:
        raise MemoryError("Insufficient headroom for a new voice model")
    if any(unicodedata.category(c) in {"Cc","Cs"} for c in text):
        raise CastUtteranceError("Invalid text")
    if call_voice and lang=="en":
        from say import SMALL
        words=text.lower().split()
        if 1<=len(words)<=24 and all(w in SMALL[:10] for w in words):
            # Never let the generator extrapolate a count or omit a leading zero.
            gap=np.zeros(1100,dtype=np.float32)
            raw=np.concatenate([piece for w in words for piece in (_digit_clip(speaker,w),gap)])
            return render_pcm(_practice_tempo(raw, speed),24000)
    if text[-1] not in "。？！?!.":
        text += ("？" if text.endswith(("吗","么","呢")) else "。") if lang in ("zh","zt","ja") else "."
    try:
        raw = _speak(text, speaker, lang, lesson)
    except CastUtteranceError:
        if not lesson or lang not in ("zh","zt"):
            raise
        # A clipped take can also be a short reply. NFKC changes several
        # Chinese punctuation marks to ASCII. Respect both forms, and never
        # split a number, a clock reading, or a short word from its clause.
        cuts = []
        for i, mark in enumerate(text):
            if mark not in "，,。？！?!；;：:、":
                continue
            if mark in ",:" and i and i+1<len(text) and text[i-1].isdigit() and text[i+1].isdigit():
                continue
            if min(sum(c.isalnum() for c in clause) for clause in (text[:i],text[i+1:])) >= 5:
                cuts.append(i+1)
        if not cuts:
            raise
        cut = min(cuts,key=lambda i:abs(2*i-len(text)))
        # One bounded retry on each half. Keep every word and the same actor.
        raw = np.concatenate((_speak(text[:cut],speaker,lang,True),
                              np.zeros(2400,dtype=np.float32),
                              _speak(text[cut:],speaker,lang,True)))
    if lesson and lang in ("zh","zt"):
        raw,speed = _match_turn(raw,speaker,speed)
    raw *= min(.89/np.max(np.abs(raw)), .104/max(.001, np.sqrt(np.mean(raw*raw))))
    return render_pcm(_practice_tempo(raw, speed), 24000)
