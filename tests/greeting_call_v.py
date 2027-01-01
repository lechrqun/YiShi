# SPDX-License-Identifier: GPL-3.0-only
"""R6V call-boundary tests with deterministic fake VAD and ASR. No devices or models."""
import io
import os
import sys
import types
from pathlib import Path
from unittest.mock import patch

os.environ.update(YISHI_THREADS="1", YISHI_LEAN="1", YISHI_CUDA_PREFETCH="0")
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"src"))
import numpy as np
with patch.dict(sys.modules,{name:types.ModuleType(name) for name in ("ctranslate2","sentencepiece","onnxruntime")}):
    import translate as t
    import voice as v
    import say

class VAD:
    def run(self, outputs, data):
        # Ignore the previous 64 samples of model context; only current frame matters.
        sample=data["input"][0,-1]
        prob=.95 if sample>.01 else .20 if sample else 0.
        return np.array([[prob]],dtype=np.float32), data["state"]

class Recognizer:
    enhanced=False
    def __init__(self):
        self.heard=""
        self.count=0
    def infer(self,*a,**kw):
        self.count+=1
        return self.heard

def frames(n, amplitude=0, *, src="zh", dst="en", ch=1, preview=True, express=True,
           reset=False, movie=False, end=False):
    data=np.full(n*v.FRAME,amplitude,dtype="<i2").tobytes()
    req=dict(cmd="listen",src=src,dst=dst,channel=ch,reset=reset,bytes=len(data),
             preview=preview,express=express,movie=movie,end=end)
    return v.dispatch(req,io.BytesIO(data))["lines"]

def single(rows, heard, translation, draft):
    assert len(rows)==1,rows
    line=rows[0]
    assert (line["heard"],line["translated"])==(heard,translation),line
    assert line["partial"] is draft and bool(line.get("candidate")) is draft,line
    return line

def test_wishes(fake):
    checks=[
      ("zh","en","元蛋快乐","元旦快乐","Happy New Year!"),
      ("zh","en","原蛋快乐！","元旦快乐！","Happy New Year!"),
      ("zh","en","祝大家元蛋快乐","祝大家元旦快乐","Happy New Year, everyone!"),
      ("zh","ja","元蛋快乐","元旦快乐","明けましておめでとうございます！"),
      ("zt","en","元蛋快樂","元旦快樂","Happy New Year!"),
      ("zt","ja","元蛋快樂","元旦快樂","明けましておめでとうございます！")]
    for src,dst,spoken,heard,expected in checks:
        d=dict(src=src,dst=dst)
        fake.heard=spoken
        before=fake.count
        assert not frames(16,5000,reset=True,**d)
        assert not frames(2,**d)
        candidate=single(frames(1,**d),heard,expected,True)
        assert not frames(4,**d)
        final=single(frames(1,**d),heard,expected,False)
        assert candidate["endMs"]==final["endMs"]==16*32
        assert v.channels[1].cursor*32-final["endMs"]==256
        assert fake.count==before+1
        assert not frames(25,**d)
    print("PASS 6 zh/zt to en/ja cases, one corrected draft and one final, 8 x 32 ms quiet, no repeat ASR")

def test_resuming(fake):
    fake.heard="原蛋快乐"
    assert not frames(15,5000,reset=True)
    single(frames(3),"元旦快乐","Happy New Year!",True)
    assert not frames(4)
    # Speak while the previous candidate has had only 7 quiet frames.
    fake.heard="元蛋快乐！谢谢你！"
    assert not frames(10,5000)
    chan=v.channels[1]
    assert chan.staged is None and chan.preview==("","")
    # No weights: test just the boundary for a longer replacement clause.
    fake.heard="也祝你元蛋快乐！"
    single(frames(3),"也祝你元旦快乐！","Happy New Year to you too!",True)
    single(frames(5),"也祝你元旦快乐！","Happy New Year to you too!",False)
    assert not frames(25)
    # Subthreshold but suspicious audio cancels the draft as well.
    fake.heard="元蛋快乐"
    assert not frames(15,5000,reset=True)
    assert frames(3)[0]["candidate"]
    assert not frames(1,100) and chan.staged is None
    assert not frames(5)
    assert not frames(22,reset=True)
    print("PASS resumed speech at 224 ms replaces the old candidate; soft voice and reset invalidate it")

def test_digits(fake):
    fake.heard="一二三。"
    assert not frames(15,5000,reset=True)
    single(frames(3),"一二三。","one two three",True)
    assert not frames(18)
    fake.heard="1234"
    assert all(r["partial"] and not r["candidate"] and r["heard"]=="1234" for r in frames(9,5000))
    assert not v.channels[1].staged
    single(frames(4),"1234","one two three four",True)
    assert not frames(17)
    single(frames(1),"1234","one two three four",False)
    assert not frames(24)
    print("PASS 21-frame pause does not commit digits, final spelled out once after 22 frames")

def test_boundaries(fake):
    fake.heard="元蛋快乐"
    for scenario in [dict(ch=0),dict(express=False),dict(express=1),dict(preview=False)]:
        assert not frames(14,5000,reset=True,**scenario)
        assert not frames(3,**scenario)
        rows=frames(5,**scenario)
        assert all(row["partial"] and not row["candidate"] for row in rows)
        assert not frames(13,**scenario)
        single(frames(1,**scenario),"元旦快乐","Happy New Year!",False)
    assert not frames(14,5000,reset=True)
    assert frames(3)[0]["candidate"]
    assert not frames(5,express=False)
    assert not frames(14,express=False,reset=True)
    # Movie text is not rewritten by the call-only normalization.
    with patch.object(v,"movie_final",return_value="元蛋快乐"),patch.object(v,"movie_text",return_value="fixture") as movie:
        assert not frames(10,5000,reset=True,movie=True)
        assert not frames(6,movie=True)
        single(frames(1,movie=True),"元蛋快乐","fixture",False)
        assert movie.call_args.args[1]=="元蛋快乐"
    # On-demand local preview flushes without authorization to send.
    single(frames(12,5000,reset=True,end=True,preview=False,express=False),"元旦快乐","Happy New Year!",False)
    print("PASS incoming, express disabled or invalid, congestion, authorization cleared, movie and local preview")

def test_timing():
    def gate(text,src="zh",n=18,out=True):
        return v.turn_quiet_frames((1,text,"ready"),1,src,n,out)
    for value in [None,(0,"元旦快乐","ready"),(1,"元旦快乐","")]:
        assert v.turn_quiet_frames(value,1,"zh",18,True)==22
    assert gate("元旦快乐",n=6)==22
    assert gate("元旦快乐",n=7)==8
    assert gate("元旦快乐",out=False)==22
    assert gate("元旦快乐…")==22 and gate("祝大家元旦快乐……")==22
    assert gate("能听清吗")==12 and gate("你说什么")==22
    assert gate("这件事情怎么办？")==13
    assert all(gate(x)==22 for x in ["1234","一二三。","１２３４！","1,2,3,4,5!", "一二三四五六七八九。"])
    assert gate("Can you hear my voice clearly?",src="en")==14
    assert gate("Can you hear my voice clearly?",src="en",out=False)==18
    print("PASS stale or empty draft, minimum voiced input, punctuation, question, digit and English lanes")

if __name__=="__main__":
    fake=Recognizer()
    with patch.dict(sys.modules,{"say":say}),patch.object(v,"_asr",fake),patch.object(v,"_vad",VAD()), \
         patch.object(t.Local,"model",side_effect=AssertionError("unexpected weights")),patch.dict(v.channels,{},clear=True):
        test_wishes(fake)
        test_resuming(fake)
        test_digits(fake)
        test_boundaries(fake)
        test_timing()
