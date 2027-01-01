# SPDX-License-Identifier: GPL-3.0-only
"""Exercise a dedicated test installation. Uses only embedded text fixtures and memory audio."""
from pathlib import Path
import base64,io,json,subprocess as sp,sys
from array import array

def smoke(root):
    root=root.resolve()
    app=root/'新的软件'
    assert (app/'preview.tag').is_file()
    data=Path((app/'resources.path').read_text('utf-8-sig').strip()).resolve()
    assert data.is_relative_to(root) and data.name=='1.0.0'
    assert not app.is_symlink() and not data.is_symlink()
    ids=sorted(p.parent.name for p in data.glob('*/.ready'))
    print('installed',len(ids),flush=True)
    assert len(ids) in (9,10,40)
    py=data/'core/engine/python.exe'
    def request(cmd,**kw):
        d=dict(cmd=cmd,**kw)
        return json.dumps(d,ensure_ascii=True,separators=(',',':')).encode('ascii')+b'\n'
    def run(rows):
        result=sp.run([py,'-I','-B','-X','utf8','-u','bridge.py'],input=b''.join(rows),cwd=app,
              capture_output=True,timeout=180,creationflags=getattr(sp,'CREATE_NO_WINDOW',0))
        if result.returncode!=0:raise RuntimeError('engine %d: '%result.returncode+result.stderr.decode('utf-8','replace')[-350:])
        items=[json.loads(s) for s in result.stdout.splitlines()]
        for i,a in enumerate(items):
            if a.get('ok') is not True: raise RuntimeError('row %s %r'%(i,a.get('error')))
        assert len(items)==len(rows),(len(items),len(rows))
        return items
    def translate(a,b,s):
        r=run([request('warm',src=a,dst=b),request('run',src=a,dst=b,texts=[s])])
        t=r[-1]['values'][0]
        print(a,b,repr(t)[:145],flush=True)
        assert isinstance(t,str) and len(t)>2 and t!=s
        if b=='zh':assert any('\u4e00'<=ch<='\u9fff' for ch in t)
        if a=="fr" and b=="zh": assert "起飞" not in t and "火车" in t
        if b=='en':assert t.isascii() or sum(c in 'abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ' for c in t)>3
    def speech(lang,text,n=0):
        out=run([request('say',src=lang,dst='en' if lang!='en' else 'zh',speaker=n,text=text,speed=1.0,policy='supertonic-3-3cadd1ee')])[0]
        pcm=base64.b64decode(out['audio'],validate=True)
        vals=array('h');vals.frombytes(pcm)
        assert len(vals)>out['rate']*.25 and max(vals)>300 and min(vals)<-300
        print('synthesized',lang,n,round(len(vals)/out['rate'],2),'seconds, memory only',flush=True)
    translate('en','zh','The blue train leaves the station at seven tomorrow morning.')
    translate('zh','en','周五下午我们一起去图书馆。')
    speech('en','Could I switch to an earlier train?')
    speech('zh','改签需要收费吗？')
    run([request('warm',src='en',dst='zh',precise=True), request('warm',src='zh',dst='en',precise=True)])
    print('PASS en and zh OCR model initialization, no screen reads',flush=True)
    if 'listen' in ids:
        run([request('hear_warm',src='en',dst='zh')]);print('PASS speech recognition initialization, no audio devices',flush=True)
    if 'multi' in ids:
        translate('fr','zh',"Le train partira demain matin à huit heures.")
        speech('fr','Bonjour, le train arrive à la gare.')
    print('PASS installed runtime on synthetic text only',flush=True)
if __name__=='__main__':
    smoke(Path(sys.argv[1]))

