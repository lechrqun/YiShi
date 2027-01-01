# SPDX-License-Identifier: GPL-3.0-only
"""Make a public, data-only catalog. Never glob a directory for uploads."""
import argparse,hashlib,json,os,re,shutil,zipfile
from pathlib import Path,PurePosixPath
BASE=Path(__file__).resolve().parents[1]
ids=set('core pair multi listen voice-en voice-zh poly ocr-en ocr-cjk ocr-ko ocr-latin ocr-eslav classic stars voice-zh-plus'.split())
ids.update('lang-'+s for s in 'en zh zt ja ko fr de es it pt ru uk nl tr pl'.split())
ids.update('pet'+str(i) for i in range(10))
def digest(f):
    with f.open('rb') as src:return hashlib.file_digest(src,'sha256').hexdigest()
def main(source,work,pins,output):
    packs={}
    for s in (BASE/'src/resource-index.tsv').read_text('utf-8-sig').splitlines():
        k,n,raw,count,h=s.split('\t');packs[k]=(int(n),int(raw),int(count),h)
    assert len(packs)==40 and set(packs)==ids
    extra=json.loads(pins.read_text('utf-8'))
    assert len(extra)==2
    wheels={item['sha']:item for item in extra}
    assign={}
    for item in extra:
        assert item['url'].startswith('https://files.pythonhosted.org/')
        for member,sha in item['files'].items():assign[sha]=(item['sha'],member)
    assets=work/'附件';assets.mkdir(exist_ok=True,parents=True)
    rows=[];runtime=[];excludes=[]
    for k,(n,raw,count,sha) in packs.items():
        f=source/f'YiShi-1.0.0-{k}.zip'
        assert f.is_file() and not f.is_symlink() and not f.is_junction() and f.stat().st_size==n and digest(f)==sha,k
        with zipfile.ZipFile(f) as ar:
            info=ar.infolist()
            assert len(info)==len(set(x.filename.lower() for x in info))==count
            assert sum(x.file_size for x in info)==raw
            for entry in info:
                name=entry.filename
                assert not PurePosixPath(name).is_absolute() and '..' not in PurePosixPath(name).parts and not any(t in name for t in (':','\\','\0'))
                assert not re.search(r'(^|/)(一式|yishi)\.exe$|\.pfx$|\.key$|\.pem$|\.pdb$|\.cs$|\.go$|\.ps1$|\.dev\.|/\.git|preview\.|settings.json|options.json|录音|画册|截图|通话记录|^私人',name,re.I),name
                if entry.file_size<=16000000 and (name.endswith(('.txt','.md','.json','.yaml','.py','.dll','.exe','.pth','.ini','.tsv')) or '/' not in name):
                    data=ar.read(entry)
                    markers=['github_pat_','ghp_','-----BEGIN PRIVATE KEY-----']
                    markers += [str(x) for x in (Path.home(),BASE) if len(str(x))>6]
                    markers += [x for x in os.environ.get('YISHI_PRIVATE_MARKERS','').split('|') if x]
                    for marker in markers:
                        if marker.encode('utf-8') in data or marker.encode('utf-16-le') in data:
                            if marker=='ghp_' and not re.search(rb'ghp_[0-9a-zA-Z]{34}',data):continue
                            raise ValueError((k,name,marker[:3]))
            if k=='core':
                dest=assets/'YiShi-1.0.0-core-online.zip'
                with zipfile.ZipFile(dest,'w') as net:
                    for ent in info:
                        data=ar.read(ent)
                        if re.search(r'/(msvcp140|vcruntime140|vcomp140)(_[0-9]+)?(-[0-9a-f]+)?\.dll$',ent.filename,re.I):
                            h=hashlib.sha256(data).hexdigest()
                            ref,inside=assign[h];excludes.append((ent.filename,len(data),h,ref,inside))
                        else:
                            z=zipfile.ZipInfo(ent.filename);z.compress_type=ent.compress_type
                            z.external_attr=ent.external_attr;z.create_system=ent.create_system
                            net.writestr(z,data,compresslevel=6)
                assert len(excludes)==7
                with zipfile.ZipFile(dest) as net:
                    assert len(net.infolist())==count-7 and net.testzip() is None
                    assert all(net.read(e.filename)==ar.read(e.filename) for e in net.infolist())
            else:
                dest=assets/f.name
                if not dest.exists():shutil.copyfile(f,dest)
                assert digest(dest)==sha
        rows.append([k,dest.name,dest.stat().st_size,digest(dest)])
    assert {f.name for f in assets.iterdir()}=={t[1] for t in rows}
    assert all(f.is_file() and f.stat().st_size<2**31 for f in assets.iterdir())
    for item in extra: runtime.append(['wheel',item['name'],item['size'],item['sha'],item['url']])
    for name,n,h,ref,inside in excludes:runtime.append(['file',name,n,h,ref,inside])
    (output/'online-assets.tsv').write_text(''.join('\t'.join(map(str,t))+'\n' for t in rows+runtime),encoding='utf8',newline='\n')
    (work/'资源包校验.sha256').write_text(''.join(row[3]+'  '+row[1]+'\n' for row in rows),encoding='utf8',newline='\n')
    print('PASS',len(rows),'public assets,',sum(r[2] for r in rows),'bytes.',len(excludes),'runtime files restored via 2 pinned upstream packages.')
if __name__=='__main__':
    p=argparse.ArgumentParser()
    for item in ['source','work','pins','output']:p.add_argument(item,type=Path)
    a=p.parse_args();main(a.source,a.work,a.pins,a.output)

