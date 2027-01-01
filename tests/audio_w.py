# SPDX-License-Identifier: GPL-3.0-only
import os,sys,base64,wave,hashlib,time,json
from pathlib import Path
import numpy as np
src=Path(__file__).resolve().parents[1]/'src'
out=Path.cwd()
sys.path.insert(0,str(out))
sys.path.insert(1,str(src))
import say,polyglot,voice
def test(key,func,*args):
    try:
        t=time.perf_counter()
        r=func(*args)
        raw=base64.b64decode(r['audio'],validate=True)
        a=np.frombuffer(raw,'<i2').astype(float)/32768
        sr=r['rate'];d=len(a)/sr;pk=abs(a).max();rms=np.mean(a*a)**.5
        clip=(abs(a)>.999).mean()
        assert 15000<=sr<=48000 and .18<d<70 and pk>.04 and rms>.004 and clip<.004,(sr,d,pk,rms,clip)
        if not key.startswith('enline'):
            with wave.open(key+'.wav','wb') as f:
                f.setparams((1,2,sr,0,'NONE','NONE'));f.writeframes(raw)
        print('PASS',key,sr,round(d,3),round(pk,4),round(rms,4),round(clip,7),hashlib.sha256(raw).hexdigest()[:16],round(time.perf_counter()-t,3),flush=True)
    except Exception as e:
        print('FAIL',key,str(e),flush=True)
samples={'zh':'你能听到我的声音吗？','zt':'星期五下午三點見。','en':'Can you hear me?','ja':'今日はいい天気ですね。','ko':'오늘 날씨가 좋네요.','fr':'Bonjour, comment allez-vous ?','de':'Wie geht es dir heute?','es':'Hola, ¿cómo estás?','pt':'Olá, como vai você?','it':'Ciao, come stai oggi?','ru':'Привет, как дела?','uk':'Привіт, як справи?','nl':'Hoe gaat het vandaag?','pl':'Jak się dzisiaj masz?','tr':'Bugün nasılsın?'}
assert set(samples)==voice.LANGS
if sys.argv[1]=='fast':
    for lang,text in samples.items():
        for i in (0,1):
            test('fast-'+lang+str(i),say.synthesize if lang in say.CN or lang=='en' else polyglot.synthesize,text,lang,i,1.0,*(() if lang in say.CN or lang=='en' else (polyglot.POLICY,)))
    for n,k in enumerate([.65,.75,.8,.9,1,1.1,1.2,1.25,1.35,1.5]):
        test('speed-'+str(n),say.synthesize,'The train leaves in ten minutes.','en',1,k)
    for lang,txt in [('zh','元旦快乐！'),('en','Happy New Year!'),('en','The meeting starts at three.'),('en','Hold on. Someone just released two seats at the back of carriage six. I’ll reserve those now.')]:
        test('demo-'+lang+str(len(txt)),say.synthesize,txt,lang,int(lang=='en'),1.)
elif sys.argv[1]=='cast':
    import natural_zh as nat
    for lang in nat.LOCALES:
        for i in range(6 if lang=='en' else 4):
            test('cast-'+lang+str(i),nat.practice,samples[lang],i,1.,lang)
elif sys.argv[1]=='bank':
    sys.path.insert(1,str(src.parent/'tests'))
    from reader_v import samples as items
    for n,s in enumerate(items()):
        test('enline-'+str(n),say.synthesize,s,'en',n%2,1.)

elif sys.argv[1]=='both':
    sys.path.insert(1,str(src.parent/'tests'))
    from reader_v import samples as items
    for n,s in enumerate(items()):
        for actor in [0,1]:
            test('enline-%d-%d'%(n,actor),say.synthesize,s,'en',actor,1.)
elif sys.argv[1]=='roles':
    import natural_zh as nat
    for lang in ['zh','zt','en']:
        test('mature-'+lang,nat.practice,samples[lang],6,1.,lang)
    for actor in [0,1]:
        for text in ['released',"Hold on. Someone just released two seats at the back of carriage six. I'll reserve those now."]:
            test(('released' if len(text)<20 else 'sentence')+'-'+str(actor),say.synthesize,text,'en',actor,1.)
    for a in [0,1,2,3]:
        test('wish-'+str(a),nat.practice,'元旦快乐！',a,1.,'zh')
