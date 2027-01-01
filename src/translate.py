# SPDX-License-Identifier: GPL-3.0-only
# Copyright (C) 2026 YiShi contributors
"""In-memory text processing for YiShi. No service, no network, no history."""
import ctypes
import os
import re
import sys
import time
import weakref
from collections import OrderedDict
from pathlib import Path

_CUDA_FILES = {
    "cublasLt64_12.dll": (674667520, "b199d1ff892a81b7fd3d57ba1781549609b41500b36008fef326038393ad46c7"),
    "cublas64_12.dll": (113716224, "9513540e4ec4c51ee9e7304138c2cc255c29a8c181f9e80c38efa25738becd99"),
}

# Verify the exact two redistributables while the unrelated Python modules
# initialize. Never look for them on the current working directory or PATH.
_cuda_check = None
_cuda_verified = None
def _verify_pair():
    import hashlib
    folder = os.environ.get("YISHI_CUDA_DIR")
    if os.name != "nt" or not folder or not Path(folder).is_absolute():
        return None
    paths = []
    try:
        for file, (size, sha) in _CUDA_FILES.items():
            path = Path(folder) / file
            if path.stat().st_size != size:
                return None
            with path.open("rb") as f:
                if hashlib.file_digest(f, "sha256").hexdigest() != sha:
                    return None
                mark=os.fstat(f.fileno())
            paths.append((path, mark.st_ino, mark.st_mtime_ns))
    except OSError:
        return None
    return paths

def _check_in_background():
    global _cuda_verified
    _cuda_verified = _verify_pair()

if os.environ.get("YISHI_CUDA_PREFETCH")=="1" and os.environ.get("YISHI_CUDA_DIR"):
    import threading
    _cuda_check = threading.Thread(target=_check_in_background,daemon=True)
    _cuda_check.start()

def _thread_budget():
    try:
        return min(5, max(1, int(os.environ.get("YISHI_THREADS", "5"))))
    except ValueError:
        return 3
THREADS = _thread_budget()
LEAN = os.environ.get("YISHI_LEAN") == "1"

os.environ['OMP_WAIT_POLICY'] = 'PASSIVE'
os.environ['KMP_BLOCKTIME'] = '0'
os.environ['OPENBLAS_NUM_THREADS'] = '1'
os.environ['OMP_NUM_THREADS'] = str(min(4,THREADS))
# Do not allocate MKL's per-model packed-weight scratch buffers. Keep
# the same int8 weights, decoding beam, and final-channel checks on CPU.
os.environ['CT2_USE_MKL'] = '0'
os.environ['CT2_PACKED_GEMM'] = '0'
os.environ['CT2_CPU_ALLOCATOR_CACHE_MB'] = '0'
import ctranslate2 as ct
import sentencepiece as sp

ROOT = Path(__file__).resolve().parent
MODELS = Path(sys.executable).resolve().parent.parent / "models"
SPLIT = MODELS.parent.name == "core" and (MODELS.parent/".ready").is_file()
def assets(name):
    """Also support monolithic developer fixtures prior to modular deployment."""
    if SPLIT:
        return MODELS.parent.parent / name
    if name == "multi":
        return MODELS / name
    if name == "poly":
        return MODELS / "voice" / name
    return MODELS / "voice"


CN = {"zh", "zt"}
CYR = {"ru", "uk"}
SCRIPTS = {"zh":r"[\u3400-\u9fff]", "zt":r"[\u3400-\u9fff]",
           "ja":r"[\u3040-\u30ff\u3400-\u9fff]", "ko":r"[\uac00-\ud7af\u1100-\u11ff\u3130-\u318f]",
           "ru":r"[А-Яа-яЁё]", "uk":r"[А-Яа-яЄєІіЇїҐґ]"}
CJK = re.compile(r"[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af]")
ZH = re.compile(r"[\u3400-\u9fff]")
TERM = re.compile(r"[\s~…:：.。?？!！]+$")
SPACE = re.compile(r"\s+")
PROTECTED = re.compile(r"(?:https?://|www\.|[a-z]:[\\/]|[\w.+-]+@[\w.-]+\.[a-z]{2,}|"
                       r"^(?:\w+[./\\_-])+\w{1,12}$|^v?\d+(?:\.\d+)*\s*(?:px|em|kb|mb|ms|hz|gb|ghz|tb|fps|bit|mb/s|am|pm|%|°c)?$|"
                       r"^(?:ctrl|cmd|alt|shift|win|esc)(?:\s*[\-+]\s*\w+)*$)",re.I)
REPEAT = re.compile(r"(.{1,10}?)\1{3,}")
IGNORE = set(("Windows Win32 Win64 MacOS Android iPhone iOS iPad Linux Debian Ubuntu GitHub GitLab Python JavaScript "
              "TypeScript Google Microsoft Intel OpenAI NVIDIA GeForce Chrome Firefox Edge Safari Opera Discord Steam "
              "YouTube Twitter Instagram TikTok WhatsApp Adobe Blender Figma Photoshop ChatGPT Claude Anthropic Codex GPT ChatGPT.com "
              "Excel Word PowerPoint Outlook Teams Zoom.us ZoomIt VisualStudio Unity VLC HTML SQL USB JPEG PNG PDF "
              "WIFI Wi-Fi JSON Markdown NumPy MATLAB Java CSS Unreal OpenGL DirectX Git Bluetooth localhost localhost: "
              "jpg txt png bmp gif svg exe gif rar zip mp3 mp4 WebP API URL HTTP HTTPS RAM CPU GPU Mbps FPS AMD RTX "
              "Ctrl Alt Shift Tab Enter Esc Del Ins Space End Caps Num Esc Backspace HDMI USB-C SSD HDD HDR SDK ID PC").casefold().split())

def cn_locale(text, lang):
    if not text or lang not in CN or sys.platform!='win32':
        return text
    count=ctypes.c_int(len(text.encode("utf-16-le"))//2)
    dst=ctypes.create_unicode_buffer(count.value*3+4)
    n=ctypes.windll.kernel32.LCMapStringEx("zh-CN",0x02000000 if lang=="zh" else 0x04000000,text,count,dst,len(dst),None,None,0)
    return dst[:n] if n>0 else text

def normalize(s):
    return SPACE.sub(" ",s.replace("\u00ad","").replace("’","'").replace("“",'"').replace("”",'"')).strip()

def key(s):
    return TERM.sub("",s.strip()).casefold()

TERMS={}
def add(a,b,x,y):
    TERMS.setdefault((a,b,key(normalize(x))),y)

def load_words():
    for line in (ROOT/"glossary.tsv").read_text(encoding="utf-8-sig").splitlines():
        if not line.strip() or line.startswith("#"): continue
        en,zh=line.split("\t")[:2]
        add("en","zh",en,zh)
        add("zh","en",zh,en)
    if SPLIT:return
    p=ROOT/"interface.tsv"
    if p.is_file():
        data=p.read_text(encoding="utf-8-sig").splitlines()
        langs=data[0].split("\t")
        for line in data[1:]:
            words=line.split("\t")
            if not line.strip() or len(words)!=len(langs): continue
            for a,x in zip(langs,words):
                for b,y in zip(langs,words):
                    if a!=b and x and y: add(a,b,x,y)
# A language can finish installing while this engine is already warm.
# Cache only pairs whose two archives have been committed.
PACKED_PAIRS=set()
def load_pair(a,b):
    if (a,b) in PACKED_PAIRS:return
    columns=[]
    for code in (a,b):
        if code not in DIALOG_LANGS and code!="zt":return
        pack=assets("lang-"+code)
        if not (pack/".ready").is_file():return
        rows=(pack/"terms.txt").read_text(encoding="utf-8").splitlines()
        if not rows or rows[0]!=code:return
        columns.append(rows[1:])
    sa,sb=("zh" if lang in CN else lang for lang in (a,b))
    for x,y in zip(*columns):
        if x and y:
            add(sa,sb,x,y)
            add(sb,sa,y,x)
    PACKED_PAIRS.update(((a,b),(b,a)))

load_words()


# Very short utterances are not good candidates for a long-form text model.
# They also occur in captions. Keep UI answers ("OK" = 确定) separate.
DIALOG_LANGS="en zh ja ko fr de es it pt ru uk nl tr pl".split()
DIALOG_ROWS=[
    ("Happy New Year","新年快乐","明けましておめでとうございます","새해 복 많이 받으세요","Bonne année","Frohes neues Jahr","Feliz Año Nuevo","Buon anno","Feliz Ano Novo","С Новым годом","З Новим роком","Gelukkig nieuwjaar","Mutlu yıllar","Szczęśliwego Nowego Roku"),
    ("Hello","你好","こんにちは","안녕하세요","Bonjour","Hallo","Hola","Ciao","Olá","Здравствуйте","Вітаю","Hallo","Merhaba","Cześć"),
    ("Hi","嗨","こんにちは","안녕","Salut","Hallo","Hola","Ciao","Oi","Привет","Привіт","Hoi","Selam","Cześć"),
    ("Okay","好的","わかりました","알겠어요","D'accord","In Ordnung","De acuerdo","Va bene","Está bem","Хорошо","Добре","Oké","Tamam","Dobrze"),
    ("Yes","是的","はい","네","Oui","Ja","Sí","Sì","Sim","Да","Так","Ja","Evet","Tak"),
    ("No","不","いいえ","아니요","Non","Nein","No","No","Não","Нет","Ні","Nee","Hayır","Nie"),
    ("Thank you","谢谢","ありがとう","감사합니다","Merci","Danke","Gracias","Grazie","Obrigado","Спасибо","Дякую","Bedankt","Teşekkürler","Dziękuję"),
    ("You're welcome","不客气","どういたしまして","천만에요","De rien","Gern geschehen","De nada","Prego","De nada","Пожалуйста","Будь ласка","Graag gedaan","Rica ederim","Proszę bardzo"),
    ("Good morning","早上好","おはようございます","좋은 아침이에요","Bonjour","Guten Morgen","Buenos días","Buongiorno","Bom dia","Доброе утро","Доброго ранку","Goedemorgen","Günaydın","Dzień dobry"),
    ("Good night","晚安","おやすみなさい","잘 자요","Bonne nuit","Gute Nacht","Buenas noches","Buonanotte","Boa noite","Спокойной ночи","На добраніч","Welterusten","İyi geceler","Dobranoc"),
    ("Goodbye","再见","さようなら","안녕히 가세요","Au revoir","Auf Wiedersehen","Adiós","Arrivederci","Adeus","До свидания","До побачення","Tot ziens","Hoşça kal","Do widzenia"),
    ("See you tomorrow","明天见","また明日","내일 봐요","À demain","Bis morgen","Hasta mañana","A domani","Até amanhã","До завтра","До завтра","Tot morgen","Yarın görüşürüz","Do jutra"),
    ("Sorry","对不起","ごめんなさい","미안해요","Désolé","Entschuldigung","Lo siento","Scusa","Desculpe","Извините","Вибачте","Sorry","Özür dilerim","Przepraszam")
]
CHAT={}
for row in DIALOG_ROWS:
    if len(row)!=len(DIALOG_LANGS):raise ValueError("Dialogue languages")
    entry=dict(zip(DIALOG_LANGS,row))
    for lang,text in entry.items():
        CHAT.setdefault((lang,key(normalize(text))),entry)
for alias,canonical in {"ok":"okay","hey":"hi","thanks":"thank you","bye":"goodbye","hi there":"hello",
                        "yep":"yes","nope":"no","thank you very much":"thank you"}.items():
    CHAT["en",alias]=CHAT["en",canonical]
for alias,canonical in {"您好":"你好","好哒":"好的","谢谢你":"谢谢","多谢":"谢谢","不用谢":"不客气","拜拜":"再见"}.items():
    CHAT["zh",alias]=CHAT["zh",canonical]

# Keep glued emoji, flags, skin tones, keycaps and family sequences intact.
_SYMBOL=r"(?:[0-9#*]\ufe0f?\u20e3|[\U0001F000-\U0001FAFF\u2600-\u27BF\u2B50\u2B55\u3030\u3297\u3299\u23E9-\u23FF\u2764][\ufe0e\ufe0f]?[\U0001F3FB-\U0001F3FF]?)"
EMOJI=re.compile("((?:"+_SYMBOL+r"(?:\u200d"+_SYMBOL+r")*)+)")
UNSAFE_RESULT=re.compile(r"[\x00-\x08\x0b\x0c\x0e-\x1f\x7f\ue000-\uf8ff\ufffd\u2047\u202a-\u202e\u2066-\u2069]|<unk>",re.I)
NUMERIC_TOKEN=re.compile(r"\d+(?:[.:,]\d+)*")
CURRENCY=re.compile(r"[$€£¥￥₩₹₽₺₴%％]")

# Only a whole spoken wish can repair a homophone. Do not use a general
# search/replace on names, order descriptions, dates or user-typed text.
_GREETING=re.compile(
    r"(?:我(?=也?(?:提前)?祝|[预預]祝))?(?P<also>也(?=提前祝|祝|[预預]祝))?"
    r"(?P<early>提前|预先|預先)?(?P<wish>祝福?|预祝|預祝)?"
    r"(?P<who>大家|各位|你们|你們|你|您|你和家人|您和家人|你全家|您全家|朋友们|朋友們|同学们|同學們)?"
    r"(?P<holiday>元旦|新年)(?:快[乐樂])(?:呀|啊|哦|哟|喲|啦|哈|喔)?(?P<tail>[!！。.~]*)"
)
_NEW_YEAR_SOUND=re.compile(r"(?:[元原圆圓园園][旦蛋丹]|元[但单單])快[乐樂]")
_WISH_AUDIENCE={"你":"to you","您":"to you","你们":"to you all","大家":", everyone","各位":", everyone",
                "朋友们":", friends","同学们":", classmates","你和家人":"to you and your family",
                "您和家人":"to you and your family","你全家":"to your whole family","您全家":"to your whole family"}

def normalize_greeting(text, lang):
    if lang not in CN or not text or len(text)>360 or not ("乐" in text or "樂" in text):
        return text
    # Preserve the surrounding words and punctuation, even in a multi-turn
    # transcription. A comma alone cannot turn a name into a holiday.
    parts=re.split(r"([。！？!?]+)",text)
    for i in range(0,len(parts),2):
        clause=parts[i]
        if len(clause)>48:continue
        compact=re.sub(r"[ \t　]","",clause)
        candidate=_NEW_YEAR_SOUND.sub("元旦快樂" if lang=="zt" else "元旦快乐",compact,count=1)
        match=_GREETING.fullmatch(candidate)
        if not match or candidate==clause.strip():
            continue
        # "祝 + name + 快乐" may address someone with a similar name.
        if match["wish"] and not match["who"] and re.search(r"[原圆圓园園][蛋丹]快",compact):
            continue
        # Don't touch either surrounding whitespace or unrelated CJK characters.
        parts[i]=clause.replace(clause.strip(),candidate,1)
    return "".join(parts)

def complete_greeting(text):
    return bool(_GREETING.fullmatch(text))

def greeting_hypothesis(text, lang):
    # An uncertain second syllable is only a reason to seek independent
    # acoustic confirmation. Never substitute this hypothesis on its own.
    if lang not in CN or not text or len(text)>32 or complete_greeting(text):
        return ""
    # Only nearby Mandarin finals (dan/duan/dang); a different real wish,
    # such as 元宵快乐, must not be considered even if a second pass drifts.
    alt=re.sub(r"[元原圆圓园園远遠源][淡但段断斷短端档檔当當荡蕩邓鄧等弹彈]快[乐樂]", "元旦快樂" if lang=="zt" else "元旦快乐",text,count=1)
    if re.match(r"^(?:我也?)?(?:预|預|提前)?祝(?:福)?[原圆圓园園远遠源]",text):return ""
    return alt if alt!=text and complete_greeting(alt) else ""

def _new_year_reply(s,b):
    m=_GREETING.fullmatch(s)
    if not m:return ""
    tail="!"
    if b=="en":
        who=_WISH_AUDIENCE.get(m["who"],"")
        if m["also"] and not who:who="to you"
        address=who if not who or who.startswith(",") else " "+who
        return ("Happy New Year"+address+(" too" if m["also"] else "")+
                (" in advance" if m["early"] or m["wish"]=="预祝" else "")+tail)
    if m["also"] or m["early"] or m["who"] or m["wish"]=="预祝":return ""
    line=CHAT["zh","新年快乐"].get(b)
    if not line:return ""
    if b=="ja":tail="！"
    if b=="fr":tail=" !"
    return line+tail

# Short spoken replies are often only two words. Decode the whole utterance,
# never a prefix: "I know you" and "I know where the station is" are different.
_TURN_EN = {
    "i do":"是的", "i see":"明白了", "i get it":"我明白了", "got it":"明白了", "i got it":"我懂了",
    "i think so":"我想是的", "i don't think so":"我觉得不是", "i don't think so either":"我也觉得不是",
    "i guess so":"我想是吧", "i hope so":"但愿如此", "i hope not":"希望不会",
    "me too":"我也是", "me neither":"我也一样", "not yet":"还没有", "not really":"不完全是",
    "i didn't know":"我之前不知道", "i had no idea":"我完全不知道",
    "i already know":"我已经知道了", "i know that":"我知道这件事",
    "i know what you mean":"我明白你的意思", "i see what you mean":"我明白你的意思",
    "i know, i know":"我知道，我知道", "i know, right":"就是啊",
    "i'm sure":"我确定", "i am sure":"我确定", "i'm not sure":"我不确定",
    "i am not sure":"我不确定", "not sure":"不确定", "are you sure":"你确定吗",
    "i'm ready":"我准备好了", "are you ready":"你准备好了吗", "i'm not ready":"我还没准备好",
    "i'm here":"我在这儿", "i'm fine":"我没事", "are you okay":"你还好吗",
    "are you all right":"你没事吧", "i'm sorry":"对不起", "i'm so sorry":"真的很抱歉",
    "it's okay":"没关系", "it's fine":"没关系", "it's my fault":"是我的错",
    "my mistake":"是我的错", "it's not your fault":"这不是你的错",
    "never mind":"算了，没关系", "no worries":"没关系", "no problem":"没问题",
    "wait for me":"等等我", "wait a minute":"等一下", "wait a second":"等一下",
    "give me a second":"稍等一下", "just a second":"等一下", "hold on a second":"稍等一下",
    "i'm on my way":"我在路上了", "almost there":"快到了", "i'll be right back":"我马上回来",
    "be right back":"马上回来", "see you later":"回头见", "long time no see":"好久不见",
    "can you hear me":"你能听见我吗", "i can hear you":"我能听见你",
    "i can't hear you":"我听不见你", "i cannot hear you":"我听不见你",
    "can you hear me now":"现在能听见我吗", "i can't hear you clearly":"我听不清你说的话",
    "can you say that again":"你能再说一遍吗",
    "what happened":"发生什么事了", "that's right":"没错", "that's true":"确实如此",
    "i will":"我会的", "i won't":"我不会的", "i'll try":"我试试看", "let's go":"我们走吧",
    "it's over":"结束了", "time's up":"时间到了", "we're out of time":"我们没时间了",
    "no way":"不可能", "of course":"当然", "of course not":"当然不会",
}
_TURN_PERSON = {"i":"我","you":"你","we":"我们","they":"他们","he":"他","she":"她"}
_TURN_OBJECT = {"me":"我","you":"你","us":"我们","them":"他们","him":"他","her":"她"}
_TURN_VERBS = {"know":"知道","agree":"同意","disagree":"不同意","understand":"明白",
               "remember":"记得","care":"在意","believe":"相信"}
def _brief_turn(core):
    # Preserve the part and the total in short quantified statements.
    m=re.fullmatch(r"(i|we|you|they|he|she) (know|knows|met|saw|invited|called|helped|asked) ([0-9]{1,5}) (?:out )?of (?:the )?([0-9]{1,5}) (students|teachers|children|people|guests|players|runners|employees|passengers|members|candidates|friends|visitors|them)",core)
    if m:
        person,verb,n,total,who=m.groups()
        if int(n)>int(total) or int(total)==0:return ""
        if verb.startswith("know") and (verb=="knows")!=(person in ("he","she")):return ""
        title={"students":"学生","teachers":"老师","children":"孩子","people":"","guests":"来宾","players":"选手","runners":"跑者","employees":"员工","passengers":"乘客","members":"成员","candidates":"候选人","friends":"朋友","visitors":"访客","them":""}[who]
        action={"know":"认识","knows":"认识","met":"见到了","saw":"看见了","invited":"邀请了","called":"给","helped":"帮助了","asked":"问了"}[verb]
        group=total+("名"+title if title else "人")
        return _TURN_PERSON[person]+action+"其中"+n+"人"+("打了电话" if verb=="called" else "")+"（共"+group+"）"
    m=re.fullmatch(r"how many (minutes|hours|days|weeks|months|years) (?:is it|has it been) since (i|you|we|they|he|she) (?:last )?(?:saw|met) (me|you|us|them|him|her|each other)",core)
    if m:
        unit={"minutes":"分钟","hours":"小时","days":"天","weeks":"周","months":"个月","years":"年"}[m[1]]
        obj=_TURN_OBJECT.get(m[3],"")
        return "距"+_TURN_PERSON[m[2]]+"上次"+("见到"+obj if obj else "见面")+"已经过去多少"+unit+"了"
    m=re.fullmatch(r"(?:it |that )?(?:seems|feels) like (?:only |just )?(yesterday|a dream|a lifetime|forever)( to me)?",core)
    if m:
        sense={"yesterday":"仿佛就在昨天","a dream":"仿佛做了一场梦","a lifetime":"仿佛过了一辈子","forever":"感觉过了好久"}[m[1]]
        return ("对我来说，" if m[2] else "")+sense
    exact=_TURN_EN.get(core)
    if exact:return exact
    m=re.fullmatch(r"(i|you|we|they) (do |don't |do not )?(know|agree|disagree|understand|remember|care|believe)",core)
    if m:
        aux,verb=m[2],m[3]
        if aux and verb=="disagree":return ""
        return _TURN_PERSON[m[1]]+("确实" if aux=="do " else "不" if aux else "")+_TURN_VERBS[verb]
    m=re.fullmatch(r"(i|you|we|they|he|she) (know|miss|love|trust|believe|need|understand)(s|es)? (me|you|us|them|him|her)",core)
    if m:
        singular=m[1] in {"he","she"}
        if (m[3] or "")!=(("es" if m[2]=="miss" else "s") if singular else ""):return ""
        verb={"know":"认识","miss":"想念","love":"爱","trust":"信任","believe":"相信","need":"需要","understand":"理解"}[m[2]]
        return _TURN_PERSON[m[1]]+verb+_TURN_OBJECT[m[4]]
    m=re.fullmatch(r"(i|we|you|they) (don't |do not )?know (his|her|your|their|my|our) (name|address|number|phone number|email address)",core)
    if m:
        noun={"name":"名字","address":"地址","number":"号码","phone number":"电话号码","email address":"邮箱地址"}[m[4]]
        owner={"his":"他","her":"她","your":"你","their":"他们","my":"我","our":"我们"}[m[3]]
        return _TURN_PERSON[m[1]]+("不" if m[2] else "")+"知道"+owner+"的"+noun
    m=re.fullmatch(r"(yes|yeah|no|well|of course), (.+)",core)
    if m and not re.search(r",",m[2]):
        rest=_brief_turn(m[2])
        if rest:return {"yes":"是的","yeah":"嗯","no":"不","well":"嗯","of course":"当然"}[m[1]]+"，"+rest
    if core.startswith(('i know ','we know ')):
        rest=core.split(' ',2)[2]
        if re.fullmatch(r"(?:i|we|you|he|she|they) (?:miss|love|trust|need)(?:s|es)? (?:me|you|us|her|him|them)",rest):
            out=_brief_turn(rest)
            if out:return _TURN_PERSON[core.split()[0]]+"知道"+out
    return ""
def _dialogue_fast(text,b):
    if len(text)>48 or not text.isascii() and re.search(r'[^\x00-\x7f…？！。]',text):return ""
    parts=re.split(r"(?<=[.!?])\s+(?=[A-Za-z])",text)
    if len(parts)>3:return ""
    rendered=[]
    for part in parts:
        m=re.fullmatch(r"([A-Za-z0-9', ]+?)([.?!。！？…]*)",part.strip())
        if not m:return ""
        core=m[1].strip().casefold()
        out=_brief_turn(core)
        if not out:return ""
        tail=m[2].replace("...","…").translate(str.maketrans("!?.","！？。"))
        if tail=="。" and out.endswith(("吗","呢")):tail="？"
        rendered.append(out+tail)
    return cn_locale("".join(rendered),b)

def quick_reply(text,a,b):
    if a==b or (a in CN and b in CN) or len(text)>96:return ""
    s=normalize(cn_locale(text,"zh") if a=="zt" else text)
    if a=="en" and b in CN:
        spoken=_dialogue_fast(s,b)
        if spoken:return spoken
    if len(text)>48:return ""
    if a in CN and "快乐" in s:
        if b=="en":
            match=re.fullmatch(r"(元宵节?|生日|中秋节?|春节|圣诞节?)快乐[。.!！]*",s)
            if match:
                return {"元宵":"Happy Lantern Festival!","生日":"Happy birthday!","中秋":"Happy Mid-Autumn Festival!",
                        "春节":"Happy Spring Festival!","圣诞":"Merry Christmas!"}[match[1] if match[1]=="春节" else match[1].rstrip("节")]
        holiday=_new_year_reply(s,b)
        if holiday:return holiday
    arranged=meeting_time(s,a,b) or chat_phrase(s,a,b)
    if arranged:return arranged
    row=CHAT.get(("zh" if a in CN else a,key(s)))
    if not row:return ""
    out=row.get("zh" if b in CN else b,"")
    if not out:return ""
    end=TERM.search(s)
    tail=end.group() if end else ""
    tail=tail.strip()
    # Keep tone and the existing sentence boundaries.
    if b in CN or b=="ja":
        tail=tail.translate(str.maketrans("!?.:","！？。："))
    else:
        tail=tail.translate(str.maketrans("！？。：","!?.:"))
        if not tail and a in CN and s=="明天见":tail="."
    out=cn_locale(out+tail,b)
    return out if out.casefold()!=s.casefold() else ""

MONEY_UNIT=r"(?:[$€£¥￥₩₹₽₺₴]|\b(?:USD|EUR|GBP|CNY|JPY|RMB)(?![A-Za-z])|人民币|人民幣|美元|美金|元|欧元|歐元|日元|英镑|英鎊|韩元|韓元)"
AMOUNT=r"\d+(?:[,，.]\d+)*"
MONEY=re.compile(r"(?:"+MONEY_UNIT+r"\s*"+AMOUNT+r"|"+AMOUNT+r"\s*"+MONEY_UNIT+r")",re.I)
CLOCK=re.compile(r"(?<!\d)(?:[01]?\d|2[0-3])[:：][0-5]\d(?:[:：][0-5]\d)?(?!\d)")
MONTHS=("january february march april may june july august september october november december").split()

def protect_money(raw):
    """Reserve one opaque mark per amount. A dropped or duplicated mark
    disqualifies that line, never guess a denomination from the model."""
    if not MONEY.search(raw) or "[" in raw or "]" in raw:return raw,{}
    amounts={}
    def mark(m):
        number=971032+len(amounts)
        while str(number) in raw or '['+str(number)+']' in amounts:number+=101
        tag="["+str(number)+"]"
        amounts[tag]=m.group(0)
        return tag
    return MONEY.sub(mark,raw),amounts

def unmask_money(value,amounts):
    if not amounts:return value
    if MONEY.search(value) or CURRENCY.search(value):return ""
    for tag,source in amounts.items():
        if value.count(tag)!=1:return ""
        value=value.replace(tag,source)
    return value

def chinese_number(chars):
    if chars.isdigit() and chars.isascii():return int(chars)
    digits="零一二三四五六七八九"
    if chars in ("两","兩"):return 2
    if len(chars)==1 and chars in digits:return digits.index(chars)
    if chars.count("十")==1:
        a,b=chars.split("十")
        if (not a or len(a)==1 and a in digits[1:]) and (not b or len(b)==1 and b in digits[1:]):
            return 10*(digits.index(a) if a else 1)+(digits.index(b) if b else 0)
    return -1

_DAYS={"今天":"today","明天":"tomorrow","后天":"the day after tomorrow","今晚":"tonight","明晚":"tomorrow evening","今早":"this morning","明早":"tomorrow morning"}
for _week,_name in zip("一二三四五六日天",("Monday","Tuesday","Wednesday","Thursday","Friday","Saturday","Sunday","Sunday")):
    for _stem in ("周","星期","礼拜"):
        for _mod,_adj in (("","on "),("这","this "),("下","next ")):
            _DAYS[_mod+_stem+_week]=_adj+_name
_DAY_NAMES="|".join(_DAYS)
_TIME_CN=r"(?P<period>凌晨|上午|下午|晚上|早上|中午|傍晚)?\s*(?P<hour>[0-9]{1,2}|[一二三四五六七八九十两零]{1,3})(?:[:：](?P<min>[0-5][0-9])|点(?:(?P<half>半)|(?P<minute>[0-5]?[0-9])分?)?)"
_MEET_CN=re.compile(r"(?P<ok>好的[，,]\s*)?(?:我们|咱们)?(?P<day>"+_DAY_NAMES+r")?\s*"+_TIME_CN+
                    r"\s*[，,]?\s*(?P<end>见面吗|见面|见吧|见吗|见|方便吗|可以吗|行吗|有空吗|怎么样|好吗|开会|开会吗|再打电话吧|再通话吧|再给我打电话吧|能再打给我吗|给我回个电话吧|能给我回个电话吗|能给我打电话吗|再给我打个电话吧|再给我打电话|再打给我吧|再给你打电话|再给你打电话吧)[。！!.？?]?")
_RANGE_CN=re.compile(r"(?:我们|咱们)?(?P<day>"+_DAY_NAMES+r")?\s*(?P<start>(?:[01]?\d|2[0-3])[:：][0-5]\d)\s*(?:到|至|–|-)\s*(?P<end>(?:[01]?\d|2[0-3])[:：][0-5]\d)\s*(?:有个会|开会|要开会|有会|有会议)[。！!.]?")
_LEAVE_CN=re.compile(r"(?:我|我们)?(?P<day>"+_DAY_NAMES+r")?\s*(?P<start>(?:[01]?\d|2[0-3])[:：][0-5]\d)\s*出发[，,]\s*(?P<part>上午|下午|晚上|早上)?\s*(?P<end>(?:[01]?\d|2[0-3])[:：][0-5]\d)\s*(?:到达|到)[。！!.]?")

def meeting_time(text,a,b):
    """Small unambiguous meeting phrases. Never invent AM/PM for a bare time."""
    if a not in CN or b!="en":return ""
    line=cn_locale(text,"zh")
    # Preserve the difference between leaving in ten minutes and being ten minutes away.
    departure=re.fullmatch(r"(?:这[班趟])?(火车|列车|高铁|大巴|班车|长途汽车)(?:还有|再过|还剩)([0-9]{1,2}|[零一二三四五六七八九十两]{1,3})分钟(?:就要|就|要)?(?:开车|发车|出发|开)(?:了)?[。.!！]?",line)
    if departure:
        delay=chinese_number(departure[2])
        if 0<delay<100:
            vehicle="train" if departure[1] in {"火车","列车","高铁"} else "bus"
            return f"The {vehicle} leaves in {delay} minute"+("s" if delay!=1 else "")+"."
    m=_RANGE_CN.fullmatch(line) or _LEAVE_CN.fullmatch(line)
    if m:
        day=(" "+_DAYS[m["day"]]) if m["day"] else ""
        start=m["start"].replace("：",":")
        end=m["end"].replace("：",":")
        if m.re is _RANGE_CN:
            return f"We have a meeting{day} from {start} to {end}."
        part=m["part"]
        h=int(end.split(":")[0])
        if part and (not h or (h>=12 and part in ("上午","早上"))):return ""
        if part and h<=12:end+=" AM" if part in ("上午","早上") else " PM"
        who="I" if line.startswith("我") and not line.startswith("我们") else "We" if line.startswith("我们") else ""
        return (f"{who}'ll leave{day} at {start} and arrive at {end}." if who else
                f"Departure{day} at {start}, arrival at {end}.")
    m=_MEET_CN.fullmatch(line)
    if not m:return ""
    ok,day,part,hour,minute,half,mins,end=m.groups()
    h=chinese_number(hour)
    if h<0 or h>23:return ""
    if day in ("今晚","明晚","今早","明早") and part:return ""
    if day in ("今早","明早") and h>=12 or day in ("今晚","明晚") and (h==0 or h==12):return ""
    if part and not 1<=h<=12:return ""
    if part=="中午" and h not in (11,12,1):return ""
    if part in ("上午","早上","晚上","凌晨","傍晚") and h==12:return ""
    when=str(h)+":"+("30" if half else (minute or mins or "0").zfill(2))
    if hour.startswith("0") and len(hour)==2:when=hour+when[when.index(":"):]
    if part:when+=" "+("AM" if part in ("上午","早上","凌晨") or (part=="中午" and h==11) else "PM")
    date=" "+_DAYS[day] if day else ""
    suffix=date+" at "+when
    ask=line.endswith(("?","？")) or end.endswith(("吗","怎么样"))
    if end=="有空吗":return "Are you free"+suffix+"?"
    if end in ("方便吗","可以吗","行吗","怎么样","好吗"):return "Would "+when+date+" work for you?"
    if end in ("开会","开会吗"):
        return ("Are we meeting"+suffix+"?" if ask else "We have a meeting"+suffix+".")
    if end in ("再打电话吧","再通话吧"):return "Let's talk on the phone"+suffix+"."
    if "给你" in end:return "I'll call you back"+suffix+"."
    if "给我" in end:
        verb="call me" if end=="能给我打电话吗" else "call me back"
        return ("Could you " if ask else "Please ")+verb+suffix+("?" if ask else ".")
    if ask:return "Shall we meet"+suffix+"?"
    msg=("Okay, see you" if ok else "See you")+suffix
    return msg+("!" if line.endswith(("!","！")) else ".")

# Keep these clauses whole in both typed and spoken conversation. The small
# general model may otherwise drop a negative clause before a short question.
_PHONE_CN=re.compile(
    r"(?:我)?(?P<when>现在|今天|今晚|明天|这会儿|这会)?(?:我)?"
    r"(?P<state>不太方便|不方便|不能|没法|没办法|无法|不太能|正在开会|在开会|正在上课|在上课|在开车)"
    r"(?P<call>打电话|打个电话|接电话|接听电话|接听|通话|讲电话|接|打)?"
    r"[，,。；;！!]\s*(?P<request>有事|有事请|麻烦|麻烦你|你能|可以|能不能|能|可不可以|请|请你|我们|我们可以|我们能|你可以)?"
    r"(?P<to>给我|给我发个|给我发条)?(?:发|发个|发条)?(?P<what>消息|信息|文字|短信|微信|个消息|条消息)(?:给我)?(?P<ending>好吗|吧|行吗|吗|可以吗)?[。.?？!！]*")
_SENT_TO_WRONG=re.compile(r"(?P<sorry>不好意思|抱歉|对不起)?[，,！! ]*(?:我)?(?:刚刚|刚才)?(?:那条|这条|上条|那条消息|这条消息|消息|信息|短信|那条信息|把消息)?(?:我)?(?:发|发送)错(?P<to>人|群|群聊|对话框|窗口|地方|聊天框)?了?[。.!！]*")
_WRONG_CHAT=re.compile(r"(?:(sorry|oops|my bad)[.!，, ]+)?(?:(?:i )?(?:just )?sent (?:that|it|this|(?:(?:a|the|this|my|your) )?(file|message|photo|picture|video|link|document|email|voice note|attachment)) (?:to|in) (?:the )?)?wrong (chat|person|group|window|thread|group chat)[.!]*",re.I)
_WRONG_OBJECT={"file":"文件","message":"消息","photo":"照片","picture":"图片","video":"视频","link":"链接","document":"文档","email":"邮件","voice note":"语音消息","attachment":"附件"}
def chat_phrase(text,a,b):
    if a in CN and b=="en":
        if re.fullmatch(r"(?:我)?(?:刚刚|刚才)?(?:我)?(?:回错了?(?:消息|信息|短信)|(?:消息|信息|短信)回错了)[。.!！]*",text):
            return "I replied to the wrong message."
        m=_PHONE_CN.fullmatch(text)
        if m:
            if "发" not in text:return ""
            state=m["state"]
            situation="I'm in a meeting" if "开会" in state else "I'm in class" if "上课" in state else "I'm driving" if "开车" in state else None
            if not situation:
                if m["call"] in (None,"接","打"):return ""
                situation="I can't take a call" if "接" in m["call"] else "I can't talk on the phone"
            elif m["call"]:return ""
            when=m["when"]
            moment=" "+_DAYS[when] if when in _DAYS else " right now" if when else ""
            q=m["ending"] in ("吗","可以吗","好吗","行吗") or text.endswith(("?","？"))
            direct=m["request"] in ("请","请你","有事","有事请","你能","你可以","麻烦","麻烦你") or m["to"] or "给我" in text
            medium=" on WeChat" if m["what"]=="微信" else ""
            if direct:
                request=("Could you message me" if q else "Please message me")+medium
                if m["request"] in ("有事","有事请"):request+=" if you need anything"
                else:request+=" instead"
            else:request=("Could we text" if q else "Let's text")+medium+" instead"
            return situation+moment+". "+request+("?" if q else ".")
        m=_SENT_TO_WRONG.fullmatch(text)
        if m:
            where={"人":"person","群":"group","群聊":"group"}.get(m["to"],"chat")
            if not m["to"] and not any(x in text for x in ("消息","短信","信息","那条","这条","上条")):return ""
            return ("Sorry, " if m["sorry"] else "")+"I sent that "+("to the wrong "+where if m["to"] else "by mistake")+"."
    if a=="en" and b in CN:
        m=_WRONG_CHAT.fullmatch(text)
        if m:
            if not m[1] and "sent " not in text.lower() and m[3].casefold() not in ("chat","group chat"):return ""
            dest={"person":"人","group":"群","group chat":"群","window":"窗口"}.get(m[3].casefold(),"聊天窗口")
            obj=_WRONG_OBJECT.get((m[2] or "").lower(),"")
            intro=("抱歉，" if m[1] else "")+"我"
            if obj: intro+="把"+obj
            return cn_locale(intro+"发错"+dest+"了。",b)
    return ""

# Recheck manual-pad traffic in the child as well as in the active
# editor. A slash command on a later line is still a command.
PRIVATE_DRAFT=re.compile(
    r"(?im)(?:^[^\S\r\n]*[!/#@]|验证码|驗證碼|密码|密碼|口令|密钥|密鑰|动态码|動態碼|安全码|安全碼|私钥|助记词|"
    r"\b(?:password|passcode|otp|pin|cvc|cvv|2fa|verification\s*code|security\s*code|one.time\s*(?:code|password))\b|"
    r"(?:secret|token|api[_ -]?key)\s*[:=]|(?:\d[ -]?){13,19}|(?<!\d)\d{6,}(?!\d)|(?<!\d)\d{3}[- ]\d{3}(?!\d)|"
    r"[\x00-\x08\x0b\x0c\x0e-\x1f\x7f\u2028\u2029\u202a-\u202e\u2066-\u2069]|[\ud800-\udfff]|\w+://|\\\\[^\\\s]+\\)"
)
_DAY_HALF=re.compile(r'(?i)(?<=\d)\s*([ap])\.?m\.?(?![a-z])|\b([ap])\.[mM]\.(?![a-z])|\b(?:morning|afternoon|evening|noon|tonight|night)\b|上午|早上|清晨|凌晨|中午|下午|傍晚|晚上|今晚|明晚|今早|明早')
_CHINESE_CLOCK=re.compile(r"(?<![\d.])([01]?\d|2[0-3])(?:点|點|時)(?:(半)|([0-5]?\d)分?)?(?!\d|儿|兒|个|點|点)")
_ENGLISH_HOUR=re.compile(r'(?i)(?<![\d:])([01]?\d|2[0-3])(?=\s*(?:[ap]\.?m\b|o[’\x27]clock|(?:this|in the|tomorrow|today|(?:on )?(?:monday|tuesday|wednesday|thursday|friday|saturday|sunday)) (?:morning|afternoon|evening)\b))')
_ZH_WRITTEN_CLOCK=re.compile(
    r"(?<![零一二三四五六七八九十百千两兩\d])([零一二三四五六七八九十两兩]{1,3})"
    r"(?:(?:点|點|時)\s*(?:(半)|([零一二三四五六七八九十两兩]{1,3})分|([0-5]?\d)分?)?|[:：]([0-5]\d))"
    r"(?:(?=一起|一块|一塊)|(?![零一二三四五六七八九十两兩\d]|点|點|儿|兒))")
def written_clock(s):
    def digit(m):
        hour=chinese_number(m[1])
        minute=30 if m[2] else chinese_number(m[3]) if m[3] else int(m[4] or m[5] or 0)
        if not 0<=hour<=23 or not 0<=minute<=59:return m[0]
        return str(hour)+":"+str(minute).zfill(2)
    s=re.sub(r"((?:星期|周|礼拜)[一二三四五六日天])(?=[零一二三四五六七八九十两兩])",r"\1 ",s)
    s=re.sub(r"(?<=\d)\s+([点點時])",r"\1",s)
    return _ZH_WRITTEN_CLOCK.sub(digit,s)

_COUNT_WORDS="zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty".split()
_COUNT_NOUNS=r"(?:tickets?|seats?|rooms?|bottles?|bags?|pack(?:age)?s?|pairs?|copies|items?|minutes?|hours?|days?|weeks?|months?|years?|people|persons?|guests?|children|adults?|boxes|books?|meals?|cups?|tables?|orders?|chairs?|sets?|files?|photos?|messages?|pages?)"
_EN_COUNT=re.compile(r"(?i)(?<![-a-z0-9])("+"|".join(_COUNT_WORDS)+r")(?=\s+"+_COUNT_NOUNS+r"\b)")
_ZH_COUNT=re.compile(r"(?<![零一二三四五六七八九十百千万两兩\d])([一二三四五六七八九十两兩]{1,3})(?=[ \t]*(?:个|個|份|张|張|位|本|间|間|把|双|雙|杯|包|盒|人|瓶|条|條|枚|套|袋|件|分钟|分鐘|小时|小時|天|页|頁))")

def count_tokens(value):
    def digit(m):
        n=chinese_number(m[1])
        return str(n) if 0<=n<=99 else m[1]
    value=_EN_COUNT.sub(lambda m:str(_COUNT_WORDS.index(m[1].lower())),value)
    return _ZH_COUNT.sub(digit,value)

def restore_period(raw,value):
    """Restore one unambiguous marker only when both times already match."""
    periods=period(raw)
    if len(periods)!=1 or period(value):return value
    original=clock_tokens(raw.replace("：",":"))
    clocks=list(CLOCK.finditer(original))
    visible=list(CLOCK.finditer(value))
    if len(clocks)!=1 or len(visible)!=1:return value
    here=visible[0]
    if value[here.end():].lstrip().lower().startswith(("in the ", "at night", "tonight","o'clock")):return value
    if not 1<=int(here[0].split(":")[0])<=12 or clock_tokens(here[0])!=clocks[0][0]:return value
    if not re.search(r"(?:清晨|早上|下午|上午|凌晨|傍晚|晚上|中午|明晚|明早|今早|今晚)\s*"+re.escape(clocks[0][0]),original):return value
    if "中午" in raw and (int(here[0].split(":")[0]) not in (1,12)):return value
    return value[:here.end()]+(" AM" if periods==["a"] else " PM")+value[here.end():]

# Resolve common informal forms of address only when the surrounding
# words refer to a person. Leave nouns such as 小王子 and 老马识途 alone.
_SURNAME=dict(zip("王李张刘陈杨黄赵吴周徐孙马朱胡郭何林高罗郑梁谢宋唐许邓韩冯曾彭萧蔡潘田董袁程曹陆钟叶余沈蒋苏魏吕丁白杜姚姜方江崔史石谭夏金秦汪邱熊",
                  "Wang Li Zhang Liu Chen Yang Huang Zhao Wu Zhou Xu Sun Ma Zhu Hu Guo He Lin Gao Luo Zheng Liang Xie Song Tang Xu Deng Han Feng Zeng Peng Xiao Cai Pan Tian Dong Yuan Cheng Cao Lu Zhong Ye Yu Shen Jiang Su Wei Lu Ding Bai Du Yao Jiang Fang Jiang Cui Shi Shi Tan Xia Jin Qin Wang Qiu Xiong".split()))
_PERSON=re.compile(r"([小老阿])(["+"".join(_SURNAME)+r"])")
def address_zh(raw):
    """Return normalized source and spellings required in the result."""
    required=[]
    def mark(m):
        lead=raw[max(0,m.start()-4):m.start()]
        tail=raw[m.end():]
        addressed=not lead and re.match(r"[，,、]|你好|您好|请问|在吗|早上好|晚上好|麻烦你|谢谢你",tail)
        role=re.search(r"(?:我和|我跟|我与|你跟|你和|他和|她和|他们和|她们和|我们和|问问|告诉|转告|通知|联系|谢谢|麻烦|发给|交给|请|叫|找|喊|让|跟|给)$",lead)
        action=re.match(r"(?:刚刚|刚才|已经|还没|今天|今晚|明天|昨天|现在|要|会|能|也|请|还|先|又|都|正在|正在帮我|刚|在|有空){0,3}"
                        r"(?:发消息|发短信|发给|给我|给你|打给|打电话|回电话|开会|参加|来接|上班|下班|把文件|同意|帮忙|说|通知|找你|问我|约|联系|签字|见面|到公司|回消息)",tail)
        if not (addressed or action or (role and (not tail or re.match(
            r"[，。,、！?？]|会在|在|有空|一起|明天|也|打个电话|回个电话|一起去|确认|吃饭|再见|来了|等|看看|的(?:文件|电话|消息|联系方式|地址|邮箱)",tail)))):return m[0]
        spelling={"小":"Xiao","老":"Lao","阿":"Ah"}[m[1]]+" "+_SURNAME[m[2]]
        required.append(spelling)
        return spelling
    return _PERSON.sub(mark,raw),required

def dialogue_clauses(raw,a,b):
    """Separate appointments with their own times before model inference.
    Avoid splitting currencies, date lists, abbreviations, names or commands."""
    if not 5<=len(raw)<=360 or EMOJI.search(raw) or "\n" in raw or "\r" in raw:return None
    if a in CN and b=="en" and raw.count("，")+raw.count(",")==1:
        if _LEAVE_CN.fullmatch(cn_locale(raw,"zh") if a=="zt" else raw):return None
        clauses=re.split(r"[,，]",raw)
        if all(len(ZH.findall(c))>=3 and CLOCK.search(clock_tokens(c)) for c in clauses):
            return [c.strip() for c in clauses]
    if a=="en" and b in CN:
        # Keep two spoken sentences from becoming one unpunctuated caption.
        clauses=re.split(r"(?<=[?!]) +(?=[A-Z])|(?<=[a-z]\.) +(?=(?:I |I['’]|Do |Could |We |Can |How |Would |Let['’]s |You |It |Should |Have |Please |What |Will |The ))",raw)
        if (1<len(clauses)<=3 and all(len(c.split())>=3 for c in clauses) and
                not re.search(r"\b(?:Mr|Mrs|Ms|Dr|etc|Prof|Jr|Sr|St)\.",raw)):
            return clauses
    return None

def join_dialogue(units,results,b):
    if not all(results):return ""
    output=[]
    for source,out in zip(units,results):
        if b in CN:
            if out[-1] not in "。？！…!?.":out+={"?":"？","!":"！"}.get(source[-1],"。")
        else:
            if out[-1] not in ".?!…":out+={"？":"?","！":"!"}.get(source[-1],".")
        output.append(out)
    return ("" if b in CN else " ").join(output)

def dialogue_result(raw,out,a,b):
    # A number may change spelling but never value, order or precision.
    # Restore digit spelling only when it exactly accounts for the explicit
    # quantities in the source. Recheck every number after restoration.
    if not out:return ""
    if a=="en" and b in CN and 0<len(raw)<96:
        # Only trim recognisable appended chat boilerplate on simple first-person
        # statements. Leave actual speech, embedded clauses and numeric facts alone.
        plain=normalize(raw).casefold()
        if (re.fullmatch(r"(?:i|we|you|they|he|she) (?:know|understand|miss|love|want|remember|think|agree|see|forgot|found) [a-z' ]+[!?.]?",plain)
                and not re.search(r"\b(?:speak|say|tell|talk|go|ahead|meet|met|hello|hi|see|glad|nice|happy|remember|recall|and|or|but|again)\b",plain)):
            match=re.fullmatch(r"(.{2,42}?)[，,。 ]*(?:说吧|說吧|我记得|我記得|很高兴见到你|很高興見到你)[。.!！… ]*",out)
            if match:out=match[1]+({"!":"！","?":"？",".":"。"}.get(raw[-1],""))
    if a=="en" and b in CN and re.search(r"\btickets?\b",raw,re.I) and re.search(
            r"\b(?:bought|buy(?:ing)?|book(?:ed|ing)?|reserv(?:e|ed|ation)|sell|price|cost|total|seats?|admission|entry|fare|concert|movie|cinema|return|flight|train|bus|show|event)\b",raw,re.I
            ) and not re.search(r"\b(?:speed(?:ing)?|park(?:ing)?|officer|car|traffic|violation|fines?|police|penalty|citations?|support|service|helpdesk)\b",raw,re.I):
        out=out.replace("罚单","票").replace("罰單","票")
        if not re.search(r"\b(?:flight|air|airline|plane|flies|flying|airfare|fly|airplane|airport|passenger)s?\b",raw,re.I):
            out=out.replace("机票","票").replace("機票","票")
    if a in CN and b=="en":
        if _DAY_HALF.search(raw):out=restore_period(raw,out)
        # 24-hour times already specify their period. Do not attach a redundant
        # PM to 15:30. Keep contradictory or ambiguous times out of the editor.
        if re.search(r"(?i)(?<!\d)(?:1[3-9]|2[0-3]):\d\d\s*a\.?m\b",out):return ""
        out=re.sub(r"(?i)(?<!\d)((?:1[3-9]|2[0-3]):\d\d)\s*p\.?m\b",r"\1",out)
    if NUMERIC_TOKEN.search(raw) and ((a in CN and b=="en") or (a=="en" and b in CN)):
        expected=numeric_order(raw)
        if numeric_order(out)!=expected:
            alternate=count_tokens(out)
            if alternate!=out and numeric_order(alternate)==expected:out=alternate
    return out

def clock_tokens(s):
    def h(m):
        return str(int(m[1]))+":"+("30" if m[2] else str(m[3] or 0).zfill(2))
    s=_CHINESE_CLOCK.sub(h,written_clock(s))
    s=_ENGLISH_HOUR.sub(lambda m:str(int(m[1]))+":00",s)
    return re.sub(r"(?<!\d)0([0-9]):(?=\d\d)",r"\1:",s)

def period(s):
    tags=[]
    for m in _DAY_HALF.finditer(s):
        if m[1] or m[2]:tag=(m[1] or m[2]).casefold()
        else:tag="a" if m[0].casefold() in ("morning","早上","上午","清晨","凌晨","今早","明早") else "p"
        if not tags or tags[-1]!=tag:tags.append(tag)
    return tags

def numeric_order(raw):
    s=clock_tokens(raw.replace("−","-").replace("－","-").replace("：",":"))
    # Compare recognized calendar expressions as ordered triples. Sorting all
    # numbers together would accept a cost being exchanged with a quantity.
    month=r"\b("+"|".join(MONTHS)+r")\s+(\d{1,2})(?:(?:,|\s)\s*(\d{4})\b)?"
    def calendar(m):
        return " ".join(filter(None,(m[3],str(MONTHS.index(m[1].casefold())+1),m[2])))
    s=re.sub(month,calendar,s,flags=re.I)
    return re.findall(r"(?<!\d)-?\d+(?:[.:,]\d+)*",s)


def keep_facts(raw,value):
    """Do not commit a private draft whose explicit numbers or amounts changed."""
    if not value or UNSAFE_RESULT.search(value):return ""
    for match in CLOCK.finditer(raw):
        stamp=match.group()
        parts=re.split(r"[:：]",stamp)
        value=re.sub(r"(?<!\d)"+r"\s*[.：:]\s*".join(parts)+r"(?!\d)",stamp,value)
    if CURRENCY.findall(raw)!=CURRENCY.findall(value):return ""
    if MONEY.findall(raw)!=MONEY.findall(value):return ""
    if NUMERIC_TOKEN.search(raw) and numeric_order(raw)!=numeric_order(value):return ""
    timed=CLOCK.search(raw) or _CHINESE_CLOCK.search(raw) or _ENGLISH_HOUR.search(raw)
    spelled=_ZH_WRITTEN_CLOCK.search(raw)
    if spelled and (period(raw) or CLOCK.search(value) or _ENGLISH_HOUR.search(value) or len(_ZH_WRITTEN_CLOCK.findall(raw))>1):
        if numeric_order(raw)!=numeric_order(value):return ""
        timed=True
    if timed:
        # Remove explicit periods that are already encoded by a 24h clock
        # only when they agree with the time. Never guess missing periods.
        def comparable(s):
            s=re.sub(r"(?:下午|傍晚|晚上)\s*(?=(?:1[3-9]|2[0-3])[:：])","",s)
            return period(s)
        left,right=comparable(raw),comparable(value)
        if left and left!=right:return ""
        if not left and right and re.search(r"(?i)(?<!\d)(?:0?[1-9]|1[0-2])[:：]\d\d",raw):return ""
    return value

def suited(s,lang):
    if not s or len(s)>850 or PROTECTED.search(s) or s.casefold() in IGNORE:return False
    if lang in SCRIPTS:
        chars=re.findall(SCRIPTS[lang],s)
        if not chars:return False
        if lang in CN and len(chars)==1 and len(re.findall(r"[a-zA-Z]",s))>3:return False
        if lang in CN and re.search(r"[\u3040-\u30ff]",s):return False
        return True
    if CJK.search(s):return False
    letters=re.findall(r"[A-Za-zÀ-ž]",s)
    if len(letters)<2 or len(letters)<len(s)*.36:return False
    if re.search(r"[{}=\\]|::|[_<>]{2,}|(?:\(\s*\))|(?:\w+_\w+)",s):return False
    if lang=="en":
        if not re.search(r"[A-Za-z]{2,}",s):return False
        if not re.search(r"[aeiouyAEIOUY]",s):return False
        if re.search(r"[\u00c0-\u024f]",s) and len(letters)<9:return False
        if len(letters)<5 and (s.isupper() or len(letters)<3):return False
        if len(s)>4 and re.search(r"[a-z][A-Z][a-z]",s) and " " not in s:return False
        if len(s.split())>=3 and sum(len(v)==1 for v in s.split())>len(s.split())*.6:return False
    return True

def cleanup(s,lang):
    s=SPACE.sub(' ',s).strip()
    s=re.sub(r"(?<=\d)\s*[:：]\s*(?=\d{2}(?:\D|$))",":",s)
    if lang in CN:
        s=re.sub(r"(?<=[\u3400-\u9fff]) +(?=[\u3400-\u9fff])","",s)
        s=re.sub(r" +(?=[。！？、：；，,;!?:.])","",s)
        s=re.sub(r"(?<=[，。！？、：；]) +","",s)
        s=re.sub(r"(?<=[\u3400-\u9fff])([,:;?!])",lambda m:m.group(0).translate(str.maketrans(",:;?!","，：；？！")),s)
        s=re.sub(r"(?<=[\u3400-\u9fff])\.$","。",s)
        s=cn_locale(s,lang)
        s=s.replace("天气很漂亮","天气很好").replace("天气非常漂亮","天气非常好")
    else:
        s=re.sub(r" +(?=[,.!?])","",s)
    if lang in CN:s=re.sub(r"(?<=[，。！？、：；]) +(?=[\u3400-\u9fff])","",s)
    return s.strip()

def source_text(s,lang):
    if lang=="zt":return cn_locale(s,"zh")
    if lang=="pl":return s.replace("ž","ż").replace("Ž","Ż")
    if lang=="fr":
        # Make the impersonal subject explicit in the common weather idiom.
        s=re.sub(r"\bil fait ((?:très |vraiment )?(?:beau|mauvais))\b",r"le temps est \1",s,flags=re.I)
    return s

def screen_source(s,a,b):
    s=source_text(s,a)
    if a=="en" and b in CN:
        s=re.sub(r"\b(?:get|take)\s+(\d+(?:\.\d+)?)%\s+off\b",r"get a \1% discount",s,flags=re.I)
        # Disambiguate software documentation and non-literal phrasal verbs
        # for the small offline model. Never rewrite the editable draft.
        obj=r"(?=(?:(?:the|our|your|these|those|this|that|my|a|an|new|next|remaining) )*(?:details?|steps?|process|proposal|design|plan|requirements?|options?|changes?|examples?|code|settings?|checklist|setup)\b)"
        s=re.sub(r"\bwalk through "+obj,"go over ",s,flags=re.I)
        s=re.sub(r"\b(installation|setup|configuration) instructions\b",r"\1 guide",s,flags=re.I)
    return s

# Small translation models can pick the aviation sense of "depart" even
# when a train is the subject. Only correct isolated rail timetable clauses.
RAIL_SUBJECT=re.compile(r"\b(?:train|trains|tren|trenes|zug|züge|treno|treni|trem|pociąg|поезд|поїзд|trein)\b|電車|列車|기차|열차",re.I)
RAIL_LEAVE=re.compile(r"\b(?:depart(?:s|ed|ing|ure)?|leaves?|left|part(?:ir(?:a|ont)?|ent|it|ira|e)?|sal(?:e|dr[aá]|ir)|fährt|fahren|abfahrt|vertrekt|parte|odjeżdża|отправля[ею]\w*|відправля\w*|kalk\w*)\b|出発|発車|출발",re.I)
RAIL_TIME=re.compile(r"^((?:下一[轮輪班趟列]|上一[班趟列]|[这這那][班趟列]|首班|末班|[该該])?(?:火[车車]|列[车車]|[电電][车車]|高[铁鐵]))"
                     r"([将在將會会于於约約准準按定時时预计預計原预延遲迟大概分半刻秒点點整正上下午今明昨早晚后後晨清深中晚上夜天地日月年周週星期一二三四五六七八九十零两兩\d:： ]{0,32})"
                     r"(?:起[飞飛]|[开開][车車])(?=[。？！.!?]|$)")
def rail_timetable(raw,value,lang):
    if lang not in CN or not RAIL_TIME.search(value) or not RAIL_SUBJECT.search(raw) or not RAIL_LEAVE.search(raw):
        return value
    if re.search(r"\b(?:fly|flight|plane|airplane|avion|avión|vol|vuelo|flug|aircraft|aereo)\b|飛行機|飞机|飛機|비행기",raw,re.I):
        return value
    return RAIL_TIME.sub(lambda m:re.sub("[轮輪]","班",m[1])+m[2]+("發車" if lang=="zt" else "发车"),value,count=1)

def screen_result(raw,s,lang):
    value=rail_timetable(raw,cleanup(s,lang),lang)
    if lang in CN and value and raw and raw[-1] in ".?!" and not raw.endswith("...") and ZH.search(value[-1]):
        value+={".":"。","?":"？","!":"！"}[raw[-1]]
    return valid(raw,value,lang)

def valid(raw,out,lang):
    if not out or out.casefold()==raw.casefold() or UNSAFE_RESULT.search(out):return ""
    # A short Chinese sentence can expand to six or more Latin characters
    # per ideograph. Reject pathological repetition without hiding valid text.
    ratio=9 if CJK.search(raw) and lang not in CN and lang not in ("ko","ja") else 5
    if len(out)>max(38,len(raw)*ratio+12) or REPEAT.search(out):return ""
    if lang in SCRIPTS and not re.search(SCRIPTS[lang],out):return ""
    if lang not in SCRIPTS and not re.search(r"[a-zA-ZÀ-ž]",out):return ""
    return out

def engine_name(a,b):
    if a=="en" and b in CN:return "en-zh"
    if a in CN and b=="en":return "zh-en"
    if a in CN and b in CN:return "script"
    return "multi"

def manual_choice(values,scores):
    """A local, confidence-constrained consensus for short, typed text."""
    if len(values)<3 or not values[0]:
        return values[0] if values else ""
    import difflib
    def facts(t):
        return re.findall(r"\d+(?:[.,:]\d+)*|[%$€£¥]|不|无|没|非|别|(?:\b(?:no|never|not|without)\b|n't)",t.lower())
    def similarity(a,b):
        return difflib.SequenceMatcher(None,a,b,autojunk=False).ratio()
    # Very different generations are not evidence for overriding the top
    # one. Preserve the top translation's numbers, currency and negation.
    clean=[re.sub(r"[\s。.!?,，！？]+","",s.lower()) for s in values]
    candidates=[i for i,s in enumerate(clean) if s and scores[0]-scores[i]<=.35 and
                facts(values[i])==facts(values[0]) and similarity(s,clean[0])>=.65]
    if len(candidates)<3:return values[0]
    def vote(i):
        return sum(similarity(clean[i],clean[j]) for j in candidates)/len(candidates)+.20*(scores[i]-scores[0])
    best=max(candidates,key=vote)
    return values[best] if vote(best)>vote(0)+.020 else values[0]

# CTranslate2 loads CUDA libraries on first use. Only load exact verified
# binaries from the resource root passed by the host process.
_cuda_handles = []
_cuda_cards = None
_compute = {"asr": "", "text": ""}
_cuda_blocked = False

def compute_state():
    return "/".join(_compute[k] or "-" for k in ("asr", "text"))

def _cuda_candidates():
    if not os.environ.get("YISHI_CUDA_DIR"):
        return []
    cuda = ctypes.WinDLL("nvcuda.dll", winmode=0x800)
    if cuda.cuInit(0) != 0:
        return []
    cards = []
    for i in range(min(16, ct.get_cuda_device_count())):
        dev, integrated, major = [ctypes.c_int() for _ in range(3)]
        name = ctypes.create_string_buffer(256)
        if (cuda.cuDeviceGet(ctypes.byref(dev), i) or
            cuda.cuDeviceGetAttribute(ctypes.byref(integrated), 18, dev) or integrated.value or
            cuda.cuDeviceGetAttribute(ctypes.byref(major), 75, dev) or major.value < 7 or
            cuda.cuDeviceGetName(name, len(name), dev)):
            continue
        if "int8_float32" in ct.get_supported_compute_types("cuda", i):
            cards.append((i, name.value.decode("utf-8","replace")))
    if not cards:
        return []
    if _cuda_check is not None:
        _cuda_check.join()
        paths = _cuda_verified
    else:
        paths = _verify_pair()
    if not paths:
        return []
    for path, identity, modified in paths:
        mark = path.stat()
        if mark.st_ino!=identity or mark.st_mtime_ns!=modified:
            return []
        _cuda_handles.append(ctypes.WinDLL(str(path), winmode=0x900))
    return cards

def _cuda_index(min_free):
    global _cuda_cards
    if _cuda_blocked or not os.environ.get("YISHI_CUDA_DIR"):
        return None
    if _cuda_cards is None:
        _cuda_cards = []
        _cuda_cards = _cuda_candidates()
    if not _cuda_cards:
        return None
    from natural_zh import nvidia_free
    free = nvidia_free()
    best = max((free.get(label, 0), idx) for idx, label in _cuda_cards)
    return best[1] if best[0] >= min_free else None

class AdaptiveModel:
    """Execute one whole operation again on CPU, including Whisper alignment.
    Do not retry a GPU-generated tensor on a CPU-only Whisper instance."""
    def __init__(self, role, factory, root, threads, min_free):
        self.role, self.factory, self.root, self.threads = role, factory, str(root), min(threads,THREADS)
        self.model = None
        self.gpu = False
        try:
            index = _cuda_index(min_free)
            if index is not None:
                self.model = factory(self.root, device="cuda", device_index=index,
                                     compute_type="int8_float32", inter_threads=1, intra_threads=1)
                self.gpu = True
                _compute[role] = "GPU"
                return
        except Exception:
            pass
        self.cpu()

    def cpu(self):
        self.model = None
        self.gpu = False
        _compute[self.role] = "CPU"
        self.model = self.factory(self.root, device="cpu", compute_type="int8",
                                  inter_threads=1, intra_threads=self.threads)

    def run(self, operation):
        global _cuda_blocked
        if self.gpu:
            try:
                return operation(self.model)
            except (RuntimeError, OSError, MemoryError, ValueError):
                _cuda_blocked = True
            # Drop the GPU traceback and its tensors before allocating CPU buffers.
            self.cpu()
        return operation(self.model)

    def translate_batch(self, *args, **kwargs):
        return self.run(lambda model: model.translate_batch(*args, **kwargs))

    def generate(self, *args, **kwargs):
        return self.run(lambda model: model.generate(*args, **kwargs))

class Model:
    def __init__(self,name):
        root=assets(name) if name=="multi" else (assets("pair") if SPLIT else MODELS)/name
        self.name=name
        self.translator=AdaptiveModel("text",ct.Translator,root,4,1536 if name=="multi" else 1024)
        # The native SentencePiece path loader can misread non-ASCII Windows paths.
        # Read the tiny vocabulary files with the Unicode-aware Python API.
        if name=="multi":
            self.src=self.tgt=sp.SentencePieceProcessor(model_proto=(root/"sentencepiece.bpe.model").read_bytes())
        else:
            self.src=sp.SentencePieceProcessor(model_proto=(root/"source.spm").read_bytes())
            self.tgt=sp.SentencePieceProcessor(model_proto=(root/"target.spm").read_bytes())
    def translate(self,items,b,review=False):
        if self.name=="en-zh": prefix=[">>cmn_Hans<<" if b=="zh" else ">>cmn_Hant<<"]
        elif self.name=="multi": prefix=["__"+("zh" if b=="zt" else b)+"__"]
        else: prefix=[]
        src=[prefix+self.src.encode(x,out_type=str)+["</s>"] for x in items]
        mx=max(len(x) for x in src)
        # Short English phrases can acquire a repeated ending with greedy
        # decoding. Keep the wider search for small batches and private drafts.
        beam=(3 if len(src)<=3 else 2 if len(src)<=14 else 1) if self.name=="en-zh" else 1
        if self.name=="zh-en" and len(src)<=3 and any(re.search(r"[，。！？；,;].*[\u3400-\u9fff]",x) for x in items):beam=3
        # Manual translation can spend a little more time comparing similar
        # candidates. Never add the additional search to the live pipeline.
        if review and self.name in ("en-zh","zh-en") and len(src)==1 and 6 <= mx <= 80:
            choices=self.translator.translate_batch(src,beam_size=7,num_hypotheses=5,return_scores=True,
                max_decoding_length=min(260,12+int(2.15*mx)),max_input_length=360,
                no_repeat_ngram_size=4,replace_unknowns=True,disable_unk=True)[0]
            values=[self.tgt.decode(tokens) for tokens in choices.hypotheses]
            return [manual_choice(values,choices.scores)]
        result=self.translator.translate_batch(src,beam_size=beam,max_decoding_length=min(260,12+int(2.15*mx)),
            max_input_length=360,no_repeat_ngram_size=4,replace_unknowns=True,disable_unk=True)
        return [self.tgt.decode(row.hypotheses[0]) for row in result]

# CTranslate2 and SentencePiece here have immutable model state. Never share
# draft text, translation caches, VAD state or voices between directions.
_shared_weights = weakref.WeakValueDictionary()
# English text recognized on screen. Never edit typed text, call captions or
# the OCR source kept for selection. Preserve opaque spans before inference.
_OCR_AMOUNT = re.compile(r"(?<!\w)([$£€])([0-9Oo]{2,10})([kKmMbB])\b")
_SCALE = re.compile(r"(?<![\w.,])([$€£]?)(\d{1,9}(?:\.\d{1,4})?)([kKmMbB])\b")
_COUNTS = {"followers":"粉丝","subscribers":"订阅者","views":"次浏览","likes":"个赞",
           "reposts":"次转发","retweets":"次转发","impressions":"次展示","shares":"次分享",
           "comments":"条评论","downloads":"次下载","users":"名用户"}
_COUNT = r"(\d+(?:[.,]\d+)*[kKmMbB]?)\s+("+"|".join(_COUNTS)+r")\b"
_NAMES = r"[A-Z][a-zA-Z0-9_-]{1,28}"
_SUBJECTS = {"companies":"公司","brands":"品牌方","businesses":"商家","advertisers":"广告商",
             "they":"他们","we":"我们","i":"我","he":"他","she":"她","you":"你"}
def _subject(name):
    return _SUBJECTS.get(name.lower(),name)

def _magnitude(token):
    # Decimal arithmetic avoids binary rounding and never guesses a scale
    # for a code, temperature or model name (e.g. a 4K display or 300 K).
    from decimal import Decimal
    m=_SCALE.fullmatch(token)
    if not m:return token
    n=Decimal(m[2])*{"k":1000,"m":1000000,"b":1000000000}[m[3].lower()]
    unit=""
    if n>=10**8:n,unit=n/10**8," 亿"
    elif n>=10000:n,unit=n/10000," 万"
    return format(n.normalize(),"f")+unit+{"$":"美元","£":"英镑","€":"欧元","":""}[m[1]]

def _screen_clean(s):
    # Require two independent readings of the same abbreviated amount before
    # resolving O/0. A lone ambiguous amount is left alone.
    values=[m.group().lower().replace('o','0') for m in _OCR_AMOUNT.finditer(s)]
    def confirm(m):
        key=m.group().lower().replace('o','0')
        if any(c.isdigit() for c in m[2]) and values.count(key)>1:
            return re.sub("[oO]","0",m.group())
        return m.group()
    s=_OCR_AMOUNT.sub(confirm,s)
    s=re.sub(r"\bA[l1]\b(?= (?:research|prompts?|models?|systems?|tools?|agents?|chatbots?|safety|training|companies|assistants?)\b)","AI",s)
    s=re.sub(r"(?<!\w)[*•]([a-zA-Z]{2,18})[*•](?!\w)",r"\1",s)
    return s

# Phrases such as "deposit" have incompatible meanings across columns.
# Only consider a few close replies in the same column of the current frame.
# Position is available during lookup and deliberately absent in the model's
# length-sorted batches. Never cache a context-dependent decision by text.
_LOAD = re.compile(r"(he|she|they|i|you|we) (already )?(had|has|have) (already )?a load (?:in|inside) (him|her|them|me|you|us)( already)?",re.I)
_DEPOSIT = re.compile(r"(?:(?:an?|the) )?(earlier|previous|prior) deposit",re.I)
_OBJECT = {"him":"他","her":"她","them":"他们","me":"我","you":"你","us":"我们"}
_BODY = {"throat":"喉咙","nose":"鼻子","mouth":"口腔","teeth":"牙齿","ears":"耳朵","skin":"皮肤",
         "face":"脸","hands":"手","anus":"肛门","rectum":"直肠","wound":"伤口","wounds":"伤口"}
_FLUID = {"mucus":"黏液","phlegm":"痰","saliva":"唾液","sweat":"汗水","blood":"血","water":"水",
          "semen":"精液","pus":"脓液","oil":"油","wax":"蜡","earwax":"耳垢","discharge":"分泌物"}
def _column_text(texts,rows,index):
    if rows is None:return ""
    x,y,h=rows[index]
    nearby=[]
    for direction in (-1,1):
        count=0
        for offset in range(1,25):
            other=index+direction*offset
            if not 0<=other<len(texts):break
            a,b,k=rows[other]
            if abs(b-y)>40*h:break
            if abs(x-a)>1.5*h or not .65*h<=k<=1.55*h:continue
            candidate=texts[other]
            if len(candidate)>420 or PROTECTED.search(candidate):continue
            # Dismiss isolated OCR artefacts without treating them as replies.
            if not re.search(r"\b[a-z]{3,}\b",candidate,re.I):continue
            nearby.append(candidate)
            count+=1
            if count==3:break
    return " ".join(nearby).casefold()

def _reply_sense(phrase,nearby):
    plain=phrase.rstrip("!?.,").strip()
    load,deposit=_LOAD.fullmatch(plain),_DEPOSIT.fullmatch(plain)
    if not load and not deposit:return ""
    end="！" if phrase.endswith("!") else "？" if phrase.endswith("?") else "。"
    bank=re.search(r"\b(?:bank(?:ing)?|checking account|savings|withdrawals?|paycheck|wire transfer|cheques?|cash|transaction)\b",nearby)
    rent=re.search(r"\b(?:landlord|lease|rental|tenants?|security deposit|rent|hotel)\b",nearby)
    if deposit and bank and not rent:return "之前存入的一笔钱"+end
    if deposit and rent and not bank:return "之前交的押金"+end
    if bank or rent or re.search(r"\b(?:cargo|shipments?|laundry|truck|sediment|minerals?|plaque|ore)\b",nearby):return ""
    intimate=(re.search(r"\b(?:semen|ejaculat(?:e|ed|ion)|sperm)\b",nearby) or
              re.search(r"\b(?:anus|rectum|vagina)\b",nearby) and
              re.search(r"\b(?:mucus|discharge|fluid)\b",nearby))
    if re.search(r"\b(?:bab(?:y|ies)|infants?|child(?:ren)?|pediatric|paediatric|patients?|diagnosis|surgery|constipation|stool)\b",nearby):
        intimate=False
    if load and _OBJECT[load[5].lower()]==_subject(load[1]):
        who=_OBJECT[load[5].lower()]
        when="已经" if load[2] or load[4] or load[6] else ""
        return who+"体内"+when+"有"+("精液" if intimate else "东西")+("了" if when else "")+end
    if deposit and intimate and (_LOAD.search(nearby) or re.search(r"\b(?:semen|sperm)\b",nearby)):
        return "是之前留下的精液"+end
    return ""

def _experience(plain):
    """Distinguish a shared experience from comprehension or receipt."""
    shared=r"(?:i (?:get|got|have|had|experience|experienced) (?:that|that problem|that symptom|the same thing)|(?:it|that) happens? to me),? (?:too|as well)"
    if re.fullmatch(shared,plain,re.I):return "我也会这样。"
    first=re.fullmatch(r"(after|when|whenever) (.+?),? "+shared,plain,re.I)
    last=re.fullmatch(shared+r" (after|when|whenever) (.+)",plain,re.I)
    match=first or last
    if not match:return ""
    event=match[2].strip(" ,")
    g=re.fullmatch(r"(?:(?:i )?(?:do |did |doing )?(?:a )?(deep |thorough )?(?:cleaning|cleansing) of|(?:i )?(deeply |thoroughly )?(?:clean|wash|cleanse|cleaned|washed|cleansed|cleaning|washing|cleansing)) (?:my |the )?([a-z]+)",event,re.I)
    if g and g[3].lower() in _BODY:
        action=("彻底" if g[1] or g[2] else "")+"清洗"+_BODY[g[3].lower()]
    else:
        event=re.sub(r"^i ","",event.lower())
        action={"run":"跑步","running":"跑步","exercise":"运动","exercising":"运动","eat":"吃饭",
                "eating":"吃饭","wake up":"醒来","waking up":"醒来","shower":"洗澡","showering":"洗澡",
                "brush my teeth":"刷牙","brushing my teeth":"刷牙","a deep cleaning":"深度清洁"}.get(event)
        if not action:return ""
    return "我"+action+("后" if match[1].lower()=="after" else "时")+"也会这样。"

def _network_phrase(s):
    """Small productive constructions where the offline pair loses counts,
    proper names or the direction of a payment. Unmatched text uses the model."""
    plain=s.rstrip("!?.,").strip()
    key=plain.casefold()
    short={"oh i see":"原来如此","ohisee":"原来如此","i see":"明白了。",
           "see dm":"请看私信。","check dm":"请看私信。","check your dms":"看看你的私信。",
           "check your dm":"请查看私信。","sent you a dm":"给你发私信了。","dm me":"私信我。",
           "let's get you set up":"我来帮你弄好。","let me get you set up":"我来帮你弄好。",
           "wtf":"这算怎么回事？","oh wow":"哇！","so this was an option":"原来还可以这样！",
           "so that was an option":"原来还可以这样！"}
    if key in short:return short[key]
    g=re.fullmatch(r"(it'?s|it is|this is|that'?s|that is) (?:just |only )?([a-z]+)",key)
    if g and g[2] in _FLUID and not s.endswith("?"):
        return ("那" if g[1].startswith("that") else "这")+("只是" if " just " in key or " only " in key else "是")+_FLUID[g[2]]+"。"
    if not s.endswith("?") and (" too" in key or " as well" in key):
        event=_experience(plain)
        if event:return event
    g=re.fullmatch(r"(?:to (him|her|you|god|the lord) be (?:the )?glory|(?:the )?glory (?:be )?to (him|her|you|god|the lord))(?: (forever|for ever|forever and ever))?",key)
    if g:
        who={"him":"他","her":"她","you":"你","god":"上帝","the lord":"主"}[g[1] or g[2]]
        return "愿荣耀"+("永远" if g[3] else "")+"归于"+who+("！" if s.endswith("!") else "。")
    match=lambda pat:re.fullmatch(pat,plain,re.I)
    g=match(r"("+_NAMES+r") (?:has )?(just )?(?:released|launched|announced|introduced) (?:the |a )?(new|latest|updated) version of ("+_NAMES+r")")
    if g and (re.fullmatch(_BRANDS,g[1]) or re.fullmatch(_BRANDS,g[4])):
        return g[1]+(" 刚刚" if g[2] else " ")+"发布了 "+g[4]+" 的新版本。"
    g=match(r"(I|we|they|you) (?:just )?(?:paid|spent) ([$£€]\d+(?:[.,]\d+)*[kKmMbB]?) (?:on|for) (?:my |our |the |a |this )?(subscription|car|ticket|flight|membership|hotel|room|meal|trip|service|repair|upgrade)")
    if g:
        what={"subscription":"订阅","car":"车","ticket":"票","flight":"机票","membership":"会员","hotel":"住宿","room":"房间","meal":"饭","trip":"旅行","service":"服务","repair":"维修","upgrade":"升级"}[g[3].lower()]
        return _subject(g[1])+"在"+what+"上花了 "+_magnitude(g[2])+"。"
    g=match(r"(we|i|they|you) (just )?(?:hit|reached|passed) "+_COUNT)
    if g:
        unit={"followers":"粉丝数","views":"浏览量","likes":"点赞数","subscribers":"订阅人数","shares":"分享次数","downloads":"下载量"}.get(g[4].lower())
        if unit:return _subject(g[1])+"的"+unit+("刚" if g[2] else "")+("突破" if "passed " in key else "达到")+"了 "+_magnitude(g[3])+("！" if s.endswith("!") else "。")
    g=match(r"(i|we|they|you) (?:just )?(?:sent|send) ("+_NAMES+r"|@[\w-]+) (?:a )?(?:dm|private message)")
    if g:return _subject(g[1])+"给 "+g[2]+" 发了私信。"
    g=match(r"(?:you|you've) saved (\d+(?:\.\d+)?)%(?: (?:on|off) (?:your|this|the) (order|purchase|subscription|booking))?")
    if g:
        what={"order":"这笔订单","purchase":"这次购物","subscription":"这次订阅","booking":"这次预订"}.get((g[2] or "").lower(),"")
        return what+"你省了 "+g[1]+"%。"
    g=match(r"meet (@[\w-]+) (?:at )?(noon|midnight|tomorrow|today)")
    if g:return {"noon":"中午","midnight":"午夜","tomorrow":"明天","today":"今天"}[g[2].lower()]+"和 "+g[1]+" 见面。"
    g=re.fullmatch(r"(?i:hey|hi|hello),? ("+_NAMES+r"|@[\w-]+)",plain)
    if g:return "嗨，"+g[1]+"！"
    g=match(r"(?:(?:man|wow|oh)[, ]+)?i wish i had "+_COUNT)
    if g:return "要是我也有 "+_magnitude(g[1])+_COUNTS[g[2].lower()]+"就好了。"
    g=match(r"(?:(but|and|so)[, ]+)?let's get (you|him|her|them|us) (?:to )?"+_COUNT+r"(?:,? (shall we|okay|ok))?")
    if g:
        who={"you":"你","him":"他","her":"她","them":"他们","us":"我们"}[g[2].lower()]
        aim="咱们帮"+who+"涨到 " if g[4].lower() in ("followers","subscribers") else "咱们争取让"+who+"有 "
        if who=="我们":aim="咱们争取达到 "
        return ("不过，" if (g[1] or "").lower()=="but" else "")+aim+_magnitude(g[3])+_COUNTS[g[4].lower()]+("，怎么样？" if g[5] else "吧。")
    g=match(_COUNT)
    if g:return _magnitude(g[1])+_COUNTS[g[2].lower()]
    g=match(r"(?:(?:i (?:am|was)|i'm) )?just (?:chit[ -]?)?chatting with ("+_NAMES+r"|@[\w-]+)(?: to (?:see|find out) (how|if) (i|we) (?:can|could) help)?")
    if g:
        more=("，看看"+_subject(g[3])+("能帮上什么忙" if g[2].lower()=="how" else "能不能帮上忙")) if g[2] else ""
        return "刚和 "+g[1]+" 聊了聊"+more+"。"
    amount=r"([$£€]\d{1,9}(?:[.,]\d+)*[kKmMbB]?)"
    g=match(r"(?:so,? )?("+_NAMES+r"|they) (just )?(?:refused|declined) to refund (?:the )?"+amount+
            r"(?: i paid (?:to use|for) ("+_NAMES+r")(?: for (?:my )?(AI research|research|work|school|a project))?)?")
    if g:
        reason={"ai research":"做 AI 研究","research":"做研究","work":"工作","school":"学习","a project":"做项目"}
        subject=_subject(g[1])
        fee=_magnitude(g[3])
        why=("我花了 "+fee+("" if fee.endswith("元") or fee.endswith("镑") else " ")+"用 "+g[4]+(" "+reason[g[5].lower()] if g[5] else "")+"，") if g[4] else ""
        return why+subject+(" 刚刚" if g[2] else " ")+"拒绝"+("给我退款。" if why else "退还 "+fee+"。")
    g=match(r"(?:so,? )?(I|we) paid "+amount+r" for (?:a|the) (service|subscription|product) (?:that )?(they|you) (?:simply |just )?(?:stopped providing|discontinued)(?:,? (?:and|but) (?:they|you) (?:keep|kept) (?:the|my|our) money)?")
    if g:
        item={"service":"服务","product":"产品","subscription":"订阅服务"}[g[3].lower()]
        return _subject(g[1])+"花了 "+_magnitude(g[2])+"买的"+item+"，"+_subject(g[4])+"说停就停了"+("，钱也没退。" if key.endswith(" money") else "。")
    g=match(r"(they|we|you|"+_NAMES+r") (?:decided to )?(ban|block|disable|restrict) (AI prompts?|AI tools?|AI models?|prompts?|accounts?) (after|before) (I|we|you) (subscribed|paid|signed up|registered)")
    if g:
        act={"subscribed":"订阅","paid":"付款","signed up":"注册","registered":"注册"}[g[6].lower()]
        what={"ai prompt":"AI 提示词","ai tool":"AI 工具","ai model":"AI 模型","prompt":"提示词","account":"账号"}[g[3].lower().rstrip("s")]
        verb={"ban":"禁用","block":"屏蔽","disable":"停用","restrict":"限制"}[g[2].lower()]
        return _subject(g[5])+act+("后，" if g[4].lower()=="after" else "前，")+_subject(g[1])+("才决定" if "decided to" in key and " after " in key else "决定" if "decided to" in key else "")+verb+(" " if what.startswith("AI") else "")+what+"。"
    g=match(r"all (my|our|your) (research |AI |writing |coding )?(prompts|requests|questions) (?:are|have been) (?:now )?(?:rejected|refused|blocked|denied)(?: now)?")
    if g:
        who={"my":"我","our":"我们","your":"你"}[g[1].lower()]
        field={"research":"研究","ai":"AI","writing":"写作","coding":"编程","":""}[(g[2] or "").strip().lower()]
        thing={"prompts":"提示词","requests":"请求","questions":"问题"}[g[3].lower()]
        return ("现在，" if re.search(r"\bnow\b",key) else "")+who+"的"+field+thing+"全被拒绝了。"
    return ""

def _screen_rewrite(text):
    # Turn informal fragments into subject-verb clauses. Keep the surrounding
    # sentence with the model instead of translating one display line at a time.
    # For less common events, let the model translate the event itself,
    # but disambiguate a shared experience from "understand"/"receive".
    if (re.search(r"\bi get that too\b",text,re.I) and
            not re.search(r"\b(?:buy|pay|order|subscribe|purchase|receive|win|earn)\b",text,re.I)):
        text=re.sub(r"^i get that too,? (?=(?:when|after|whenever) i )","The same thing happens to me ",text,flags=re.I)
        text=re.sub(r"^((?:when|after|whenever) i .+?),? i get that too([.!]?)$",r"\1, the same thing happens to me\2",text,flags=re.I)
    text=re.sub(r"^the (?:(clever|smart|brilliant) )?PR (?:tricks?|tactics?|strateg(?:y|ies)) that (companies|businesses|brands|advertisers) (?:do|use|employ) by ",
               lambda m:m[2].capitalize()+" have a "+("clever " if m[1] else "")+"public relations strategy: they ",text,flags=re.I)
    text=re.sub(r"\b(?:rewarding|reward) (only )?the (biggest|largest|top|most popular) (?:influencers|creators) with (free (?:stuff|gifts|products|goods|items|samples))\b",
                lambda m:("only " if m[1] else "")+"give "+("free products" if m[3].lower()=="free stuff" else m[3])+" to the most popular Internet celebrities",text,flags=re.I)
    text=re.sub(r"\beven (?:when|if) they financially (?:don't|do not) need (?:it|them)\b","even though they can afford to buy it themselves",text,flags=re.I)
    text=re.sub(r"\b(?:top|leading) influencers\b","the most popular Internet celebrities",text,flags=re.I)
    return text

def _screen_polish(raw,value,b):
    if not value:return value
    if b=="zt":value=cn_locale(value,"zh")
    if re.search(r"(?i)\b(?:starts?|begins?|ends?|opens?|closes?)\s+at\s+",raw):
        value=re.sub(r"([零一二两三四五六七八九十\d]{1,3})时(?=开始|结束|开门|关门)",r"\1点",value)
    # A small model sometimes appends a copy of its English input to a
    # fabricated Chinese gloss. Do not paint the guess on top of the source.
    phrase=normalize(raw).strip(" !?.,").casefold()
    if (re.search(r"[a-z] [a-z]",phrase) and phrase in normalize(value).casefold()
            and not _SCREEN_FACT.search(raw) and not PROTECTED.search(raw)):
        return ""
    if re.search(r"\b(?:followers|influencers|reposts|DMs?|subscribers)\b",raw,re.I):
        value=value.replace("追随者","粉丝").replace("关注者","粉丝").replace("影响力者","网红").replace("互联网名人","网红").replace("网络名人","网红").replace("网上名人","网红")
        if re.search(r"\bDMs?\b",raw):value=re.sub(r"\bDMs?\b","私信",value)
    if re.search(r"\bPR (?:strategy|tricks?|tactics?)\b",raw,re.I):
        value=value.replace("公共关系策略","公关策略").replace("公共关系战略","公关策略")
        value=re.sub(r"公司有一(?:个|种)聪明的公关策略[：:]\s*(?:它们|他们)?","这些公司真会做公关：",value)
        if "网红" in value:
            value=value.replace("最受欢迎的网红","最有名的网红").replace("它们自己买得起","这些人自己就买得起")
            value=value.replace("即使他们自己买得起","哪怕他们自己完全买得起")
        if "free stuff" in raw.lower():
            value=value.replace("只向最有名的网红提供免费产品","只给最有名的网红送东西")
            value=value.replace("即使这些人自己就买得起","明明人家自己就买得起")
    if re.search(r"\b(?:"+_BRANDS+r")\b",raw):
        for name in _BRANDS.split("|"):
            if name in raw and name not in value:return ""
    # Only localise compact units that survived translation, after facts checks.
    for match in re.finditer(_COUNT,raw,re.I):
        token=match[1]
        if _SCALE.fullmatch(token):
            value=re.sub(r"(?<![a-zA-Z0-9.])"+re.escape(token)+r"(?![A-Za-z0-9])",_magnitude(token),value,flags=re.I)
    return cn_locale(value,b)

_BRANDS = r"Claude Code|GitHub Copilot|Codex|Flowith|Anthropic|OpenAI|Claude|ChatGPT|Neuralink|Grok|GitHub|Gemini|YouTube|TikTok|WhatsApp|Instagram"
_SCREEN_FACT = re.compile(
    r"(?<!\w)@[a-zA-Z0-9_]{1,30}\b|\b(?i:"+_BRANDS+r")(?: [vV]?\d+(?:\.\d+){1,3})?\b|"
    r"(?<![\w.,])(?:[$£€]\d+(?:[.,]\d+)*[kKmMbB]\b|\d+(?:[.,]\d+)*[kKmMbB]?\s+(?i:"+"|".join(_COUNTS)+r")\b)")
def _fact_value(raw):
    count=re.fullmatch(_COUNT,raw,re.I)
    if count:return _magnitude(count[1])+_COUNTS[count[2].lower()]
    if _SCALE.fullmatch(raw):return _magnitude(raw)
    return raw

def _masked_screen(local,items,b,infer):
    # Keep handles, product names and complete count+unit expressions out of
    # subword decoding. Use a separate cache namespace from calls and drafts.
    out={}; batch={}
    for source in items:
        ck=("screen-en",b,source)
        if ck in local.cache:
            local.cache.move_to_end(ck)
            out[source]=local.cache[ck]
            continue
        if not infer:
            out[source]=None
            continue
        facts={}
        def protect(m):
            number=971032+len(facts)
            while str(number) in source or str(number) in facts:number+=101
            tag=str(number)
            facts[tag]=m.group()
            return "["+tag+"]"
        marked=_SCREEN_FACT.sub(protect,source)
        marked=re.sub(r"\b(?:a )?DM\b","a private message",marked)
        marked=re.sub(r"(?i)\b(hit|reached) (?=\[97\d+\])","reached ",marked)
        if not re.search(r"[A-Za-z]{2}",marked):
            out[source]=""
            local.cache[ck]=""
        else:batch[source]=(marked,facts)
    if not batch:
        while len(local.cache)>(512 if LEAN else 2048):local.cache.popitem(last=False)
        return out
    decoded=local.model("en-zh").translate([s for s,_ in batch.values()],b)
    for source,result in zip(batch,decoded):
        _,facts=batch[source]
        restored=rendered=result
        # Verify both presence and order of numbers before changing notation.
        for tag,original in facts.items():
            pattern=r"(?<!\d)(?:\[\s*"+tag+r"\s*\]|"+tag+r")(?!\d)"
            restored,n=re.subn(pattern,lambda m:original,restored)
            rendered=re.sub(pattern,lambda m:_fact_value(original),rendered)
            if n!=1:
                restored=""
                break
        value=keep_facts(source,restored)
        if value:
            # The restored English quantity may now touch a Chinese character.
            # Substitute by the verified tags, not a second word-boundary regex.
            value=rendered
            if "AI model" in source:value=value.replace("AI模式","AI 模型")
            value=re.sub(r"。{2,}$","。",value)
            if "post" in source.lower():value=value.replace("员额","帖子")
            if re.search(r"\b(?:hit|reached)\b",source,re.I):value=value.replace("到达","达到")
            if re.search(r"\blaunch(?:ed|es)?\b",source,re.I) and re.search(_BRANDS,source):
                value=value.replace("发射","发布")
            value=screen_result(source,cn_locale(value,b),b)
        out[source]=value
        local.cache["screen-en",b,source]=value
    while len(local.cache)>(512 if LEAN else 2048):local.cache.popitem(last=False)
    return out


# Technology announcements, status badges and compact controls have their
# own grammar. Keep numbers and identifiers literal, even with no model loaded.
_APP_NAMES=("Claude Code","GitHub Copilot","ChatGPT","OpenAI","Codex","Gemini","Claude",
            "GPT","Flowith","DeepSeek","Cursor","Copilot","Google AI Pro","AI Ultra",
            "Opus","Sonnet","Fable","Astra","Haiku","Mistral","Grok","Qwen","Llama")
_CASE_NAMES={s.casefold():s for s in _APP_NAMES}
_PRODUCT_PATTERN="|".join(map(re.escape,_APP_NAMES))
_VERSIONED=r"(?:[A-Za-z][\w-]{1,24}(?: [A-Za-z][\w-]{1,14})? v?\d+(?:\.\d+){1,3})"
_ITEM=r"(?:"+_VERSIONED+"|"+_PRODUCT_PATTERN+")"
_ITEM_LIST=_ITEM+r"(?:\s*(?:\+|&|,| and )\s*"+_ITEM+r"){0,9}"
_NUM=r"\d{1,9}(?:,\d{3})*(?:\.\d+)?[kKmM]?"
_BARE_URL=re.compile(r"(?i)(?:^|[\s(<])(?:[a-z0-9-]+\.)+[a-z]{2,24}(?:[/#?][^\s]*|\.\.+|…|$)")
def _display_names(value):
    def name(m):return _CASE_NAMES.get(m.group().casefold(),m.group())
    value=re.sub(r"(?i)\b(?:"+_PRODUCT_PATTERN+r")\b",name,value)
    return re.sub(r"\s*(?:&| and )\s*"," 和 ",value,flags=re.I)

def _quota_phrase(line):
    s=line.strip(' .!').casefold()
    s=re.sub(r"\ba[l1] (?=ultra|pro)","ai ",s)
    terms={"usage":"用量","view usage":"查看用量","model":"模型","models":"模型",
           "daily limit":"每日额度","weekly limit":"每周额度","monthly limit":"每月额度",
           "usage limit":"用量上限","usage limits":"用量上限","usage details":"用量详情",
           "remaining credits":"剩余额度","credits left":"剩余额度","reset time":"重置时间",
           "upgrade to ai ultra":"升级至 AI Ultra","higher limits on ai ultra":"AI Ultra 额度更高"}
    if s in terms:return terms[s]
    m=re.fullmatch(r"(\d+(?:[.,]\d+)?%)\s*(left|remaining|used|available)(?:\s+[o0@])?",s)
    if m:return ("已用" if m[2]=="used" else "剩余")+m[1]
    m=re.fullmatch(r"(\d+)\s*(h|hrs?|hours?|days?|minutes?)\s+limit",s)
    if m and re.fullmatch(r"\d+h",s.split()[0]):return m[1]+"h 限额"
    if m:return m[1]+{"h":"小时","d":"天","m":"分钟"}[m[2][0]]+"限额"
    m=re.fullmatch(r"(?:resets?|renews?|refreshes?)\s+in\s+((?:[0-9oil]{1,3}\s*(?:days?|hours?|hrs?|minutes?|mins?|seconds?|secs?|[dhms])\s*){1,4})",s)
    if m:
        units=re.findall(r"([0-9oil]+)\s*([dhms])[a-z]*",m[1])
        if not any(c.isdigit() for c in m[1]):return ""
        time="".join(n.translate(str.maketrans("oil","011"))+{"d":"天","h":"时","m":"分","s":"秒"}[u] for n,u in units)
        time=time.replace("时","小时").replace("分","分钟")
        return time+("后重置" if s.startswith("reset") else "后更新")
    m=re.fullmatch("("+_ITEM_LIST+r") models?",line.strip(' .!'),re.I)
    if m:return _display_names(m[1])+" 模型"
    return ""

def _offer_clause(clause):
    s=clause.strip(" .!?")
    match=lambda p:re.fullmatch(p,s,re.I)
    m=match(r"("+_NUM+r") free ("+_ITEM_LIST+r") (passes|licenses|subscriptions|invites|seats|trials|accounts|keys)")
    if m:
        unit={"passes":"通行证","licenses":"授权","subscriptions":"订阅","invites":"邀请码","seats":"席位",
              "trials":"试用名额","accounts":"账号","keys":"密钥"}[m[3].lower()]
        return "免费送出 "+m[1]+" 份 "+_display_names(m[2])+" "+unit
    m=match(r"(?:the )?(last|final|first) (?:drop|giveaway|release) (?:of|in) (\d{4})")
    if m:return m[2]+" 年"+("首次" if m[1].lower()=="first" else "最后一次")+("发布" if "release" in s.lower() else "发放")
    m=match(r"("+_NUM+r") free credits? for ("+_ITEM_LIST+r")(?:\s*[·•|]\s*([A-Za-z][\w .-]{1,28}))?")
    if m:return m[1]+" 点免费额度可用于 "+_display_names(m[2])+(" · "+m[3] if m[3] else "")
    m=match(r"(biggest (?:this time|yet|so far)|this time|new offer|bonus)\s*:\s*(.+)")
    if m:
        value=_offer_clause(m[2]) if len(m[2])<len(s)-6 and ":" not in m[2] else ""
        if value:return ("这次规模最大" if m[1].lower().startswith("biggest") else
                         {"this time":"这次","new offer":"新优惠","bonus":"额外福利"}[m[1].lower()])+"："+value
    m=match(r"("+_NUM+r") (free )?(credits?|tokens?|points?)( each| per user| per person)?(?:[,;]\s*(?:including )?("+_ITEM_LIST+r")( included)?)?")
    if m:
        if m[5] and not (m[6] or "including" in s.casefold()):return ""
        kind="额度" if m[3].lower().startswith("credit") else "积分" if m[3].lower().startswith("point") else "Token"
        amount=m[1]+(" 点额度" if kind=="额度" else " "+kind)
        if m[4]:
            amount="每人"+("可免费获得 " if m[2] else "可获得 ")+amount
        elif m[2]:
            amount="免费赠送 "+amount
        return amount+("，包含 "+_display_names(m[5]) if m[5] else "")
    m=match(r"("+_ITEM_LIST+r") (?:is |are )?included")
    if m:return "包含 "+_display_names(m[1])
    m=match(r"(\d+(?:\.\d+)?)\s*(?:x|×|times) (?:the )?(?:last|previous) (?:one|drop|round|offer|time|amount)")
    if m:return "是上次的 "+m[1]+" 倍"
    m=match(r"(run|use|try) (them|it|all models|all agents) (?:on|in) ([a-z][a-z0-9-]{1,24})(?:'s)? (infinite canvas|workspace|dashboard|editor|platform)(?:,\s*(?:every|all) (top |leading )?(agent|model|tool)s? in one place)?")
    if m:
        where={"infinite canvas":"无限画布","workspace":"工作区","dashboard":"控制面板","editor":"编辑器","platform":"平台"}[m[4].lower()]
        action={"run":"运行","use":"使用","try":"试用"}[m[1].lower()]
        obj={"it":"它","them":"它们","all models":"所有模型","all agents":"所有智能体"}[m[2].lower()]
        tail=({"agent":"智能体","model":"模型","tool":"工具"}[m[6].lower()] if m[6] else "")
        return "在 "+_display_names(m[3])+" 的"+where+"上"+action+obj+("，"+("顶尖" if m[5] else "各类")+tail+"一应俱全" if tail else "")
    m=match(r"(happy new year|merry christmas|happy holidays|happy birthday)")
    if m:return {"happy new year":"新年快乐","merry christmas":"圣诞快乐","happy holidays":"节日快乐","happy birthday":"生日快乐"}[m[1].lower()]+"！"
    if match(r"thank me(?: later)?"):return "回头再谢我吧" if "later" in s.lower() else "记得谢我哦"
    return ""


# Short references, school texts and paper headings. Initials do not identify
# a person. Use an official name only for the unabridged, unambiguous byline.
_BYLINE=re.compile(r"((?:[A-ZÀ-ÖØ-Þ][\wÀ-ÿ'’-]{0,27}\.? ){1,4}[A-ZÀ-ÖØ-Þ][\wÀ-ÿ'’-]{1,34})[ ,]+et al\.?")
_RESEARCH_ZH={"scientific reports":"《科学报告》","abstract":"摘要","references":"参考文献",
              "research article":"研究论文","experimental results":"实验结果","reading notes":"阅读笔记",
              "study population":"研究对象","author contributions":"作者贡献","key findings":"主要发现"}
_ACADEMIC_SUBJECTS={"domestic cats":"家猫","domestic dogs":"家犬","dogs":"狗","cats":"猫","animals":"动物",
           "infants":"婴儿","babies":"婴儿","children":"儿童","people":"人们","humans":"人类",
           "adults":"成年人","listeners":"听者","participants":"参与者","birds":"鸟类","mice":"小鼠",
           "students":"学生","we":"我们","they":"它们","toddlers":"幼儿","researchers":"研究人员"}
_OBJECTS={"names":"名字","words":"词语","sounds":"声音","voices":"嗓音","colors":"颜色","colours":"颜色",
          "tones":"声调","faces":"面孔","letters":"字母","signals":"信号","nouns":"名词","pictures":"图片",
          "vowels":"元音","images":"图像","shapes":"形状","songs":"歌曲","odors":"气味","smells":"气味",
          "noise":"噪声","speech":"言语","languages":"语言","numbers":"数字","strangers":"陌生人"}
def _noun_en(s):
    m=re.fullmatch(r"(?:(their own|their|other|unfamiliar|familiar|similar|our own|the|different|human|general) )?([a-z]+)",s)
    if not m or m[2] not in _OBJECTS:return ""
    return {None:"","the":"","their":"自己的","their own":"自己的","our own":"我们自己的","other":"其他",
            "unfamiliar":"陌生的","familiar":"熟悉的","similar":"相似的","different":"不同的","human":"人类的",
            "general":"普通"}[m[1]]+_OBJECTS[m[2]]
def _academic_en(text):
    if len(text)>235:return ""
    heading=_RESEARCH_ZH.get(text.casefold())
    if heading:return heading
    m=_BYLINE.fullmatch(text)
    if m:
        # Sophia University lists Atsuko Saito as 齋藤慈子.
        name={"Atsuko Saito":"斋藤慈子"}.get(m[1])
        return (name or m[1]+" ")+"等"
    if not re.search(r"(?i)\b(?:discriminat|distinguish|differentiat)",text):return ""
    m=re.fullmatch(r"(?:(these|our|the) (results|findings|data) (?:show|indicate|suggest)(?: that)? )?"
                   r"([a-z ]{2,29}?)(?: \(([a-z]{3,22} [a-z]{3,24}(?: [a-z]{3,24})?)\))? "
                   r"(?:(can|cannot|can't|are able to|are unable to) )?(?:discriminate|distinguish|differentiate) "
                   r"(.{1,42}?) from (.{1,42}?)([.!]?)",text,re.I)
    if not m:return ""
    lead,nouns,subject,taxon,modal,one,two,mark=m.groups()
    subject=_ACADEMIC_SUBJECTS.get(subject.lower())
    a,b=_noun_en(one.lower()),_noun_en(two.lower())
    if not subject or not a or not b:return ""
    if taxon:
        if subject not in ("家猫","家犬","猫","狗","小鼠","鸟类","人类","动物"):return ""
        subject+="（学名："+taxon.capitalize()+"）"
    prefix=""
    if lead:
        prefix={"these":"这些","our":"我们的","the":""}[lead.lower()]+{"results":"结果","findings":"研究发现","data":"数据"}[nouns.lower()]
        prefix+=("提示，" if " suggest " in text.lower() else "表明，")
    ability="不能" if (modal or "").lower() in ("can't","cannot","are unable to") else "能"
    return prefix+subject+ability+"区分"+a+"和"+b+{"":"","!":"！",".":"。"}[mark]
def _academic_zh(text):
    if len(text)>150:return ""
    label={"阅读笔记":"Reading notes","读书笔记":"Reading notes","研究结果":"Findings","实验结果":"Experimental results",
           "实验方法":"Methods","参考文献":"References","研究目的":"Objectives","研究方法":"Methods","主要发现":"Key findings"}.get(text)
    if label:return label
    m=re.fullmatch(r"(家猫|猫|家犬|狗|幼儿|婴儿|鸟类|儿童|孩子|学生|动物)(能否|能不能|能|可以|不能|无法)"
                   r"(辨认出|认出|听出|辨别出|区分|分辨|辨别|识别)(自己的|其他|陌生的|熟悉的|相似的)?"
                   r"(名字|姓名|声音|单词|词语|颜色|图像|面孔|形状|音调|气味)"
                   r"(?:[和与](其他|陌生的|熟悉的|相似的)?(名字|姓名|声音|单词|词语|颜色|图像|面孔|形状|音调|气味))?(吗?)([。?？!]?)",text)
    if not m:return ""
    who,ability,verb,p1,n1,p2,n2,q,end=m.groups()
    obj={"名字":"names","姓名":"names","单词":"words","词语":"words","声音":"sounds","颜色":"colors","图像":"images",
         "面孔":"faces","形状":"shapes","音调":"tones","气味":"smells"}
    adj={None:"","自己的":"their own ","其他":"other ","陌生的":"unfamiliar ","熟悉的":"familiar ","相似的":"similar "}
    sub={"家猫":"domestic cats","家犬":"domestic dogs","猫":"cats","狗":"dogs","幼儿":"toddlers","鸟类":"birds",
         "婴儿":"infants","儿童":"children","孩子":"children","学生":"students","动物":"animals"}[who]
    question=bool(q or end in ("?","？") or ability in ("能否","能不能"))
    negative=ability in ("不能","无法")
    if question and negative:return ""
    before="Can "+sub+" " if question else sub.capitalize()+(" cannot " if negative else " can ")
    predicate=("distinguish " if n2 or verb in ("分辨","区分","辨别") else "recognize ")+adj[p1]+obj[n1]
    if n2:predicate+=" from "+adj[p2]+obj[n2]
    return before+predicate+("?" if question else "!" if end=="!" else "." if end else "")

def _structured_ui(text):
    if not text or len(text)>460:return ""
    if len(text)<=82:
        label=_quota_phrase(text)
        if label:return label
    if not re.search(r"(?i)\b(?:free|credits?|tokens?|included|drop|run|use|try|thank|happy|merry|points?)\b|\d[x×] ",text):return ""
    result=_offer_clause(text)
    if not result:return ""
    numbers=lambda t:re.findall(r"\d+(?:[.,]\d+)*",t)
    return result if numbers(text)==numbers(result) else ""

def _screen_english(local,texts,b,infer,rows=None):
    """Batch all uncached sentences. Missing/inconsistent facts can invalidate
    a sentence, never discard its translated neighbours or inject new numbers."""
    groups=[]
    pending={}
    for index,raw in enumerate(texts):
        text=_screen_clean(normalize(raw))
        if _BARE_URL.search(text):
            groups.append([(text,"",None)])
            continue
        term=_academic_en(text)
        if term:
            groups.append([(text.rstrip("."),cn_locale(term,b),None)])
            continue
        # Correct O in a thousands group only when the same amount and
        # unit are independently visible in this frame.
        if rows and re.search(r"\d,[0-9Oo]{3}\b",text):
            def amount(m):
                token=m.group().replace("O","0").replace("o","0")
                return token if any(j!=index and token.casefold() in s.casefold() for j,s in enumerate(texts)) else m.group()
            text=re.sub(r"(?i)\b\d{1,3},[0-9o]{3} (?:free )?credits?\b",amount,text)
        if re.search(r"(?i)\d,(?=[\do]{3}\b)\d*o",text):
            groups.append([(text,"",None)])
            continue
        if (PROTECTED.search(text) or EMOJI.search(text) or len(text)>850 or
                re.search(r"\b(?:Mr|Mrs|Ms|Dr|Prof|Sr|Jr|St|etc|[A-Z])\.",text)):
            chunks=[text]
        else:
            # OCR may drop the space after punctuation or the author may
            # start a second sentence in lowercase. Only relax the boundary
            # for clear clause starts; never split decimals or host names.
            chunks=re.split(r"(?<=[.?!])\s+(?=[A-Z]|(?:after|when|whenever|then|but|we|it|they|i|he|she|that|this|run|use|try|thank|please|you|all) |\d+(?:\.\d+)?[x×] )"
                            r"|(?<=[a-z][.?!])(?=(?:[Aa]fter|[Ww]hen|[Ww]henever|Then|But|We|It|They|I|He|She|That|This) )",text)
        parts=[]
        for chunk in chunks:
            direct=_structured_ui(chunk)
            if not direct and len(chunk)<=360 and not PROTECTED.search(chunk):
                if re.search(r"\b(?:load|deposit)\b",chunk,re.I):
                    nearby=_column_text(texts,rows,index)
                    if len(chunks)>1:nearby+=" "+" ".join(x for x in chunks if x!=chunk).casefold()
                    direct=_reply_sense(chunk,nearby)
                if not direct:direct=_network_phrase(chunk)
            if direct:
                parts.append((chunk,cn_locale(direct,b),None))
            elif any(any(c in 'Oo' for c in m[2]) for m in _OCR_AMOUNT.finditer(chunk)):
                parts.append((chunk,"",None))
            else:
                key=_screen_rewrite(chunk)
                parts.append((chunk,None,key))
                pending[key]=None
        groups.append(parts)
    if pending:
        marked=[s for s in pending if _SCREEN_FACT.search(s) and "[" not in s and "]" not in s and
                not PROTECTED.search(s) and not EMOJI.search(s) and not CJK.search(s) and
                not re.search(r"[{}=\\]|::",s) and 2<=len(s.split()) and len(s)<=420]
        protected=_masked_screen(local,marked,b,infer)
        regular=[s for s in pending if s not in protected]
        if regular:pending.update(zip(regular,local.execute(regular,"en",b,infer)))
        pending.update(protected)
    results=[]
    for group in groups:
        values=[]
        for original,direct,key in group:
            value=direct if key is None else pending[key]
            if value is None:break
            values.append(value if key is None else _screen_polish(original,value,b))
        if len(values)!=len(group):results.append(None)
        elif not any(values):results.append("")
        else:
            # Preserve untranslatable spans verbatim; do not output dangling
            # model prompts, half an amount or an empty replacement rectangle.
            rendered=[]
            for (src,_,_),out in zip(group,values):
                if out and src.endswith((".","?","!")) and out[-1] not in ".?!。！？":
                    out+={".":"。","?":"？","!":"！"}[src[-1]]
                rendered.append(out or src+" ")
            value="".join(rendered).rstrip()
            results.append(re.sub(r"。{2,}$","。",value))
    return results

class Local:
    def __init__(self):
        self.loaded=None
        self.cache=OrderedDict()
    def model(self,name):
        if name=="script":return None
        if self.loaded is None or self.loaded.name!=name:
            self.loaded=None
            self.loaded=_shared_weights.get(name)
            if self.loaded is None:
                self.loaded=Model(name)
                _shared_weights[name]=self.loaded
        return self.loaded
    def warm(self,a,b):
        name=engine_name(a,b)
        if name=="script":return
        if self.loaded and self.loaded.name==name:return
        self.model(name).translate(["你好" if a in CN else "Hello."],b)
    def lookup(self,s,a,b):
        if not s or a==b:return ""
        if a in CN and b in CN:return valid(s,cn_locale(s,b),b)
        sa="zh" if a in CN else a
        sb="zh" if b in CN else b
        simplified=cn_locale(s,"zh") if a=="zt" else s
        k=key(simplified)
        if not k:return ""
        if sa=="en" and sb=="zh":
            term=_academic_en(s)
            if term:return cn_locale(term,b)
        elif sa=="zh" and sb=="en":
            term=_academic_zh(simplified)
            if term:return term
        if SPLIT:load_pair(a,b)
        base=TERMS.get((sa,sb,k))
        if base:
            if s.endswith(("…","...")):base+="…"
            elif s.endswith((":", "：")):base+="：" if b in CN else ":"
            return cn_locale(base,b)
        known=quick_reply(s,a,b)
        if known:return known
        if not suited(s,a):return ""
        ck=(a,b,s)
        if ck in self.cache:
            self.cache.move_to_end(ck)
            return self.cache[ck]
        return None
    def draft(self,text,a,b):
        """No screen cache, no dropped numbers, no generated control characters."""
        if not text or a==b or len(text)>360 or PROTECTED.search(text) or PRIVATE_DRAFT.search(text):return ""
        if a in CN and b in CN:return valid(text,cn_locale(text,b),b)
        units=dialogue_clauses(text.strip(),a,b)
        if units:
            translated=join_dialogue(units,[self.draft(unit,a,b) for unit in units],b)
            checked=keep_facts(text.strip(),valid(text.strip(),translated,b))
            if not checked or PRIVATE_DRAFT.search(checked):return ""
            return text.replace(text.strip(),checked,1)
        parts=re.split(r'(\r\n|\r|\n)',text)
        changed=False
        for line in range(0,len(parts),2):
            fragments=EMOJI.split(parts[line])
            for i in range(0,len(fragments),2):
                block=fragments[i];raw=block.strip()
                if not raw:continue
                result=quick_reply(raw,a,b)
                if not result:
                    if not suited(raw,a):continue
                    source=source_text(raw,a)
                    protected=[]
                    if a in CN and b=="en":source,protected=address_zh(source)
                    source,amounts=protect_money(source)
                    model=self.model(engine_name(a,b))
                    if len(model.src.encode(source,out_type=str))>340:return ""
                    result=unmask_money(cleanup(model.translate([source],b)[0],b),amounts)
                    if any(name not in result for name in protected):return ""
                result=keep_facts(raw,valid(raw,dialogue_result(raw,result,a,b),b))
                if not result or "\n" in result or "\r" in result:return ""
                fragments[i]=block.replace(raw,result,1)
                changed=True
            parts[line]="".join(fragments)
        value="".join(parts) if changed else ""
        if not value or PRIVATE_DRAFT.search(value) or EMOJI.findall(value)!=EMOJI.findall(text):return ""
        return value

    def execute(self,texts,a,b,infer=True,review=False):
        raw=[normalize(x) for x in texts]
        # Translate prose on either side of emoji, in one batch. Retain the
        # original Unicode graphemes in their original order, never model guesses.
        if any(EMOJI.search(s) for s in raw):
            pieces=[EMOJI.split(s) for s in raw]
            units=[v.strip() for line in pieces for v in line[::2] if v.strip()]
            found=iter(self.execute(units,a,b,infer) if units else [])
            outputs=[]
            for line in pieces:
                changed=pending=False
                for i in range(0,len(line),2):
                    term=line[i].strip()
                    if not term:continue
                    v=next(found)
                    if v is None:pending=True
                    elif v:
                        line[i]=line[i].replace(term,v,1);changed=True
                outputs.append(None if pending else "".join(line) if changed else "")
            return outputs
        result=[self.lookup(s,a,b) for s in raw]
        if not infer:return result
        pending=list(dict.fromkeys(raw[i] for i,r in enumerate(result) if r is None))
        if pending:
            m=self.model(engine_name(a,b))
            protected=[protect_money(screen_source(s,a,b)) for s in pending]
            outputs=m.translate([item[0] for item in protected],b,review=True) if review else m.translate([item[0] for item in protected],b)
            for x,y,(_,amounts) in zip(pending,outputs,protected):
                out=screen_result(x,dialogue_result(x,unmask_money(y,amounts),a,b),b)
                if amounts or NUMERIC_TOKEN.search(x) or CURRENCY.search(x) or CURRENCY.search(out):
                    out=keep_facts(x,out)
                self.cache[a,b,x]=out
            for i,r in enumerate(result):
                if r is None:result[i]=self.cache[a,b,raw[i]]
            while len(self.cache)>(512 if LEAN else 2048):self.cache.popitem(last=False)
        return result
