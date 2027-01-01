# SPDX-License-Identifier: GPL-3.0-only
"""Offline regression for the turn filter. No driver, models or audio devices."""
import ast
import unicodedata
import numpy as np
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / 'src'
# Load the actual DSP, not the engine bootstrap (also works on a build host).
module = ast.parse((ROOT/'natural_zh.py').read_text(encoding='utf-8-sig'))
module.body = [n for n in module.body
               if (isinstance(n,ast.FunctionDef) and n.name in ('_register','_match_turn'))
               or (isinstance(n,ast.Assign) and getattr(n.targets[0],'id','') in
                   ('_LESSON_COLOUR','_LESSON_TAKES'))]
exec(compile(module, 'natural_zh.py', 'exec'))
import re
catalog=(ROOT/'StudyCasting.cs').read_text('utf-8-sig').split('StudyCast[] Library=')[1]
roles=dict(re.findall(r'new StudyCast\("([^"]+)","[^"]*","[^"]*","(\d+)"\)',catalog))
turns=[]
for row in (ROOT/'listening-room.txt').read_text('utf-8-sig').splitlines():
    if row.startswith('@'):
        pair=roles[row.split('|',1)[1]]
    if row.startswith(('A|','B|')):
        actor=int(pair[-1 if row[0]=='B' else 0])
        turns.append((actor,unicodedata.normalize('NFKC',row.split('|')[-1])))
assert len(roles)==24 and len(turns)==275 and _LESSON_TAKES and set(_LESSON_TAKES).issubset(turns)
print('PASS all 275 turns and cast choices from the 24 tracks')
assert set(_LESSON_COLOUR)=={0,1,2,3,6}
print('PASS normalized script cues match the assigned roles')
def part(f,level):
    time=np.arange(12000)/24000.
    return (level*np.sin(2*np.pi*f*time)*np.hanning(len(time))**.1).astype(np.float32)
def peak(x):
    return np.argmax(abs(np.fft.rfft(x*np.hanning(len(x)),48000)))/2.
def rms(x):
    return np.sqrt(np.mean(x*x))

for actor,(center,_) in _LESSON_COLOUR.items():
    for ratio in (.82,1.,1.24):
        src=np.concatenate((part(center*ratio*.9,.08),part(center*ratio*1.12,.14),
                            part(center*ratio,.13),part(center*ratio,.09)))
        baseline=src.copy()
        for speed in (.65,1.,1.1,1.5):
            y,actual=_match_turn(src,actor,speed)
            assert np.isfinite(y).all() and y.dtype==np.float32
            assert np.array_equal(src,baseline)
            assert abs(len(y)/actual-len(src)/speed)<2
            assert .947<speed/actual<1.046
            first,second=[s[500:-500] for s in np.array_split(y,4)[:2]]
            assert abs(peak(second)/peak(first)-1.12/.9)<.016
            assert rms(second)>1.23*rms(first)
            if ratio==1.:assert speed==actual
            elif ratio==.82:assert speed>actual
            else:assert speed<actual
        other=(actor+1)%4
        _match_turn(part(136.,.1),other,1.)
        _match_turn(src,other,1.4)
        again,rate=_match_turn(src,actor,speed)
        assert np.array_equal(y,again) and actual==rate
    for short in (np.zeros(49000,dtype=np.float32),part(163.,.05)):
        y,actual=_match_turn(short,actor,1.1)
        assert y is short and actual==1.1
    print('PASS actor',actor,'pitch intervals, emphasis, duration, no playback history')
assert _match_turn(src,4,1.)[0] is src
print('PASS no adjustment on unprofiled voices')

# Exercise the actual exception handler in isolation, including speech rejected
# by the length validator. Check the actor and text after every retry.
f=ast.parse((ROOT/'natural_zh.py').read_text(encoding='utf-8-sig'))
f.body=[n for n in f.body if isinstance(n,ast.FunctionDef) and n.name=='practice']
class Rejected(ValueError): pass
attempts=[]
def take(text,actor,lang,lesson):
    attempts.append((text,actor,lang,lesson))
    if len(attempts)==1:raise Rejected()
    return np.full(10000,.07,np.float32)
context=dict(np=np,re=re,unicodedata=unicodedata,LOCALES={'zh':'chinese','zt':'chinese','en':'english'},
             _current=True,_practice_line=lambda *args,**kw:None,cn_locale=lambda x,y:x,
             _speak=take,CastUtteranceError=Rejected,_clock=lambda m:m.group(),
             _match_turn=lambda a,s,v:(a,v),_practice_tempo=lambda a,s:a,render_pcm=lambda a,h:a)
exec(compile(f,'natural_zh.py','exec'),context)
for text,lang,lesson,ok in [
    ('改签窗口就在前面，记得带上证件。','zh',True,True),
    ('请在大厅等一下。工作人员快到了。','zh',True,True),
    ('這裡等一下吧！馬上就要開車了。','zt',True,True),
    ('这张车票价值12,000美元左右。','zh',True,False),
    ('我们将在12:34准时发车。','zh',True,False),
    ('不够长，行吗？','zh',True,False),
    ('改签窗口就在前面，记得带上证件。','zh',False,False),
    ('This was a rejected phrase, without a recording.','en',True,False)]:
    attempts.clear()
    try:
        result=context['practice'](text,1,1.,lang,True,lesson)
    except Rejected:
        assert not ok and len(attempts)==1
    else:
        assert ok and len(attempts)==3 and len(result)==22400
        assert attempts[0][0]==attempts[1][0]+attempts[2][0]
    assert all(actor==1 and target==lang and flag==lesson for _,actor,target,flag in attempts)
print('PASS 8 cases: bounded clause retry, original speaker, text, digits, timestamps and non-lesson scope')
