# SPDX-License-Identifier: GPL-3.0-only
"""Isolated offline channel tests. No microphone, driver or clipboard."""
from pathlib import Path
import io, sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'src'))
import voice as v
import natural_zh as n
from types import SimpleNamespace
from unittest.mock import patch
import numpy as np

valid={"一二三":"one two three","１２３４！":"one two three four",
       "1234":"one two three four","零零七。":"zero zero seven","幺二〇三":"one two zero three",
       "两、二、兩":"two two two","1，2，3":"one two three"," 01 05 ":"zero one zero five",
       "一，二，三，四。":"one two three four","0":"zero","四五六七八九":"four five six seven eight nine",
       "123456789012345678901234":"one two three four five six seven eight nine zero one two three four five six seven eight nine zero one two three four"}
for a,b in valid.items():assert v.call_digits(a)==b,(a,v.call_digits(a))
for s in ["",None,"1234567890"*3,"...","我的号码是123","明天三点","123.45","12:05","一百零四",
          "one two three","(123)","0-9","123@example.com","2+1","七号","-20","￥123"]:
    assert not v.call_digits(s),s
print("PASS digit forms and non-numeric exclusions")

def simulated(text,ch=1,movie=False,src='zh',dst='en',draft=False):
    def capture(*args):
        if draft:
            state.preparing=True
            yield np.ones(512,dtype=np.float32),True
            state.preparing=False
        yield np.ones(800,dtype=np.float32),False
    state=SimpleNamespace(src=src,dst=dst,quiet=4,voiced=12,staged=None,capture=capture,frames=[],preview=("", ""),
        start=1,finish=3,cursor=4,local=None,preparing=False)
    with patch.dict(v.channels,{ch:state}),patch.object(v,'warm'),patch.object(v,'_asr',SimpleNamespace(infer=lambda *a,**k:text)), \
        patch.object(v,'movie_final',return_value=text),patch.object(v,'movie_text',return_value='normal'):
        return v.dispatch(dict(cmd='listen',src=src,dst=dst,bytes=0,channel=ch,movie=movie,express=True),io.BytesIO())['lines']
for a,b in valid.items():
    assert simulated(a)[0]['translated']==b
    lines=simulated(a,src='zt',draft=True)
    assert len(lines)==2 and lines[0]['candidate'] and lines[0]['partial'] and not lines[1]['partial']
    assert all(r['heard']==a and r['translated']==b for r in lines)
for args in [dict(movie=True),dict(ch=0),dict(src='en',dst='zh'),dict(dst='ja')]:
    assert simulated('1234',**args)[0]['translated']=='normal'
assert simulated('总共123元')[0]['translated']=='normal'
print("PASS direct and staged final, zh & zt, untouched film/inbound/other languages")
with patch.object(v,"_asr",SimpleNamespace(infer=lambda *a,**kw:"零零七。")):
    assert v.confusing_number("2007","zh",np.zeros(2400))
    assert not v.confusing_number("007","zh",np.zeros(2400))
    assert not v.confusing_number("零零后","zh",np.zeros(2400))
    assert not v.confusing_number("请拨2007","zh",np.zeros(2400))
for ambiguous in ("令零次","令名词","领宁节","零零期"):
    assert simulated(ambiguous)[0].get("uncertainNumber")
assert simulated("零零后")[0]["translated"]=="normal"
print("PASS conflicting double-zero reading withheld, no guessed correction")
def gpu(kind,free,driver):
    with patch.object(n,'_module',return_value=True),patch.object(n,'adapters',return_value=[(b'Vulkan0','NVIDIA fixture',kind,free,8192)]), \
        patch.object(n,'nvidia_free',return_value=driver),patch.dict(n.os.environ,{"YISHI_CAST":"gpu-call"}):
        try:return n._backend()[1]
        except MemoryError:return None
assert gpu(1,5500,{'NVIDIA fixture':3510})==b'Vulkan0'
for args in [(1,4400,{}),(1,3000,{'NVIDIA fixture':4500}),(1,5200,{'NVIDIA fixture':3100}),(2,6800,{'NVIDIA fixture':7000})]:
    assert gpu(*args)==None
print("PASS low-RAM GPU verification, no CPU or integrated fallback")

if "--synthetic" in sys.argv:
    import base64,io,say,voice
    def speak_check(text,speaker=0):
        reply=say.synthesize(text,"zh",speaker,1.0,True)
        sound=voice.waveform(base64.b64decode(reply["audio"]))
        data=np.pad(np.interp(np.arange(0,len(sound),reply["rate"]/16000),np.arange(len(sound)),sound),(2400,12000))
        pcm=np.round(data*32767).astype("<i2").tobytes()
        replies=voice.dispatch(dict(cmd="listen",src="zh",dst="en",channel=1,reset=True,end=True,preview=False,express=True,bytes=len(pcm)),io.BytesIO(pcm))
        final=[r for r in replies["lines"] if not r["partial"]]
        expected=voice.call_digits(text)
        assert len(final)==1 and expected
        line=final[0]
        if line.get("uncertainNumber"):
            # Stress cases are allowed to abstain, never to send the wrong
            # number. Keep distinct from the required 123 and 1234 fixtures.
            assert not line["translated"] and expected in ("zero zero seven","two zero zero seven")
            print("BLOCKED conflicting number",speaker,text)
        else:
            assert line["translated"]==expected,(text,line["heard"],line["translated"],expected)
            print("PASS",speaker,text,expected)
    for s in [0,1]:
        for text in ["一二三。","一二三四。","零零七。","二零零七。","零、零、七。","一、二、三、四。","一二三四五六。"]:
            speak_check(text,s)
