# SPDX-License-Identifier: GPL-3.0-only
"""Synthetic PCM only. Time 96 ms packets against a virtual playback clock."""
import io, os, sys, time, statistics, ctypes as c
from pathlib import Path
sys.path.insert(0,sys.argv[1])
base=Path(sys.argv[2])
class Mem(c.Structure):
    _fields_=[('cb',c.c_uint),('fault',c.c_uint)]+[(k,c.c_size_t) for k in 'peak ws x y z t p q private'.split()]
def rss():
    m=Mem()
    m.cb=c.sizeof(m)
    assert c.windll.psapi.GetProcessMemoryInfo(c.c_void_p(-1),c.byref(m),m.cb)
    return tuple(int(x/1048576) for x in (m.ws,m.peak,m.private))

def now():return time.perf_counter()*1000
start=now()
import translate as t, voice
voice.dispatch(dict(cmd='hear_warm',src='en',dst='zh',dual=True,prepare=True),io.BytesIO())
print("ready",round(now()-start),t.compute_state(),"MiB",rss(),flush=True)
for code in ("en","zh"):
    buf=(base/(code+'-test.raw')).read_bytes()
    target='zh' if code=='en' else 'en'
    channel=int(code=='zh')
    pkt=3072
    timeline=[]
    for idx in range(3):
        final=[];partial=[];times=[];cursor=0
        samples=buf+bytes(pkt*15)
        for i in range(0,len(samples),pkt):
            data=samples[i:i+pkt]
            tick=(i+len(data))/32
            t0=now()
            response=voice.dispatch(dict(cmd='listen',src=code,dst=target,channel=channel,bytes=len(data),
                reset=i==0,end=False,preview=True,movie=False),io.BytesIO(data))
            cost=now()-t0
            cursor=max(tick,cursor)+cost
            times.append(cost)
            for line in response["lines"]:
                (partial if line["partial"] else final).append((cursor,cost,line))
        assert len(final)==1 and final[0][2]["translated"],(code,len(final),final)
        sent,cost,line=final[0]
        displayed=min([ms for ms,_,p in partial if p["heard"]==line["heard"] and p["translated"]==line["translated"]]+[sent])
        end=line["endMs"]
        timeline.append([round(partial[0][0]) if partial else -1,round(displayed-end),round(sent-end),round(sum(times)),round(cost,2)])
    print(code,'first partial / matching text after VAD / confirmed after VAD / work ms / final packet ms',timeline,flush=True)
    print(code,line["heard"],"/",line["translated"],flush=True)
print("end MiB",rss(),flush=True)
