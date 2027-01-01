# SPDX-License-Identifier: GPL-3.0-only
"""Model-independent call boundaries. No devices, recorded voices or network."""
from pathlib import Path
import sys,os,io
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"src"))
os.environ.pop("YISHI_CUDA_DIR",None)
os.environ["YISHI_LEAN"]="1"
os.environ["YISHI_THREADS"]="2"
import translate as t,voice as v,numpy as np
assert t.THREADS==2 and t.LEAN

class FakeWeights:
    count=0
    def __init__(self,name):
        FakeWeights.count+=1
        self.name=name
    def translate(self,items,b):
        assert len(items)<=3
        return ["翻译完成。"]*len(items)

t.Model=FakeWeights
a,b=t.Local(),t.Local()
assert a.model("multi") is b.model("multi") and FakeWeights.count==1 and a.cache is not b.cache
assert a.model("en-zh") is not b.model("zh-en")
assert len(v.prepare_group(a,["The train will arrive tomorrow.", "My brother is coming back."],"en","zh"))==2

class FakeRecognizer:
    enhanced=False
    def __init__(self):self.count=0
    def infer(self,pcm,*args,**kw):
        self.count+=1
        return "I have something else to tell you." if (pcm>.18).any() else "Please wait for me at the station."
v._asr=FakeRecognizer()
v.Channel.score=lambda self,block:1. if block[0] else 0.
v._vad=object()
v.warm=lambda *a,**k:None
v.live_text=lambda local,text,*a,**k:"我还有话要说。" if "something" in text else "请在车站等我。"
def step(channel,val,n,reset=False,preview=True,express=False):
    raw=(np.ones(n*v.FRAME,dtype="<i2")*val).tobytes()
    return v.dispatch({"cmd":"listen","channel":channel,"src":"en","dst":"zh","reset":reset,"bytes":len(raw),"preview":preview,"express":express},io.BytesIO(raw))["lines"]
def final(rows):return [r for r in rows if not r["partial"]]
def staged(ch):
    assert not final(step(ch,3100,30,True))
    early=step(ch,0,8)
    assert not final(early) and v.channels[ch].staged
staged(0)
reads=v._asr.count
assert not final(step(0,0,9))
row=final(step(0,0,1))
assert len(row)==1 and v._asr.count==reads and row[0]["endMs"]==30*32
assert not step(0,0,50)
staged(0)
assert not final(step(0,0,5))
assert not final(step(0,8600,20))
row=final(step(0,0,23))
assert len(row)==1 and "something" in row[0]["heard"] and "还有" in row[0]["translated"]
staged(1)
assert not final(step(1,0,30,True))
assert not v.channels[1].staged
assert not step(1,3100,30,True,False)
assert not step(1,0,10,False,False)
assert len(final(step(1,0,12,False,False)))==1
print("PASS: separate per-side caches, shared multilingual weights, grouped decoding, single final, pause/resume invalidation at 416 ms, reset, congested stream without previews")

# Only a complete outgoing utterance on a confirmed connection can
# start local synthesis. A draft is never a send instruction.
def mine(value,n,reset=False,preview=True):
    return step(1,value,n,reset,preview,True)
assert not final(mine(3100,30,True))
rows=mine(0,4)
assert not final(rows) and rows[0]["candidate"]
assert not final(mine(0,9))   # 416 ms thinking pause
assert not final(mine(8600,20))
assert not final(mine(0,5))
rows=final(mine(0,9))
assert len(rows)==1 and "something" in rows[0]["heard"] and "还有" in rows[0]["translated"]
assert not mine(0,30)
assert not final(mine(3100,30,True))
assert mine(0,4)[0]["candidate"]
assert not final(mine(0,30,True))
assert not mine(3100,30,True,False)
assert not mine(0,21,False,False)
assert len(final(mine(0,1,False,False)))==1
assert not final(step(0,3100,30,True,True,True))
assert not step(0,0,4,False,True,True)
assert not final(step(0,0,10,False,True,True))
assert len(final(step(0,0,8,False,True,True)))==1
v._asr.infer=lambda *a,**kw: "If I remember what he said,"
assert not final(mine(3100,32,True))
assert not final(mine(0,4))
assert not final(mine(0,17))
assert len(final(mine(0,1)))==1
print("PASS: outgoing draft never sent, continuation at 416ms replaces it, reset, congestion, incoming unchanged, unfinished clauses wait 704 ms")
