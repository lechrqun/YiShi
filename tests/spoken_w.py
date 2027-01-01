# SPDX-License-Identifier: GPL-3.0-only
"""Offline synthetic utterances, no microphone, network, desktop or chat."""
from pathlib import Path
import io,sys,base64,re,time,wave
import numpy as np
sys.path.insert(0,str(Path.cwd()))
import voice,say,translate
def feed(x,source,language,express=True):
    packet=3072
    raw=x+bytes(packet*24)
    lines=[]
    before=time.perf_counter()
    for i in range(0,len(raw),packet):
        data=raw[i:i+packet]
        res=voice.dispatch(dict(cmd='listen',src=source,dst=language,channel=1,bytes=len(data),reset=i==0,end=False,preview=True,movie=False,express=express),io.BytesIO(data))
        lines.extend(line for line in res['lines'] if not line['partial'])
    return ' '.join(x['heard'] for x in lines),' '.join(x['translated'] for x in lines),round(1000*(time.perf_counter()-before))
def pcm(s,actor=0,rate=1.):
    r=say.synthesize(s,'zh',actor,rate)
    data=np.frombuffer(base64.b64decode(r['audio']),'<i2')
    return np.interp(np.arange(0,len(data),r['rate']/16000.),np.arange(len(data)),data).astype('<i2').tobytes()
voice.dispatch(dict(cmd='hear_warm',src='en',dst='zh',dual=True,prepare=True),io.BytesIO())
tests=0;errors=0
for actor in (0,1):
    for speed in [.85,1.,1.1,1.25]:
        x=pcm('元旦快乐！',actor,speed)
        for prefix in [0,96,320]:
            for language in (['en','ja'] if speed==1. else ['en']):
                a,b,t=feed(bytes(prefix*32)+x,'zh',language)
                good='元旦快乐' in a and ('Happy New Year' if language=='en' else '明けまして') in b
                tests+=1;errors+=not good
                print(('OK' if good else 'MISS'),actor,speed,prefix,language,a,b,t,sep='\t',flush=True)
print('wish',tests,errors,flush=True)
for msg in ['元宵快乐！','元宵节快乐！','鸡蛋快乐！','勇敢快乐！','完蛋快乐！','周末快乐！','生日快乐！','中秋快乐！','元旦快乐吗？','这个鸡蛋很新鲜。','谢谢你！','元旦放假几天？','明天见！','祝你元旦快乐！','祝大家元旦快乐！','新年快乐！','我想改签。','你好，你能听到我的声音吗？','一二三','零一二三']:
    a,b,t=feed(pcm(msg),'zh','en')
    print('CHECK',msg,a,b,t,sep='\t',flush=True)
