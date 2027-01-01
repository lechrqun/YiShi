# SPDX-License-Identifier: GPL-3.0-only
"""Join our fixed resource manifest and a verified public GitHub asset list.
Never fetches a manifest or allows a URL to override a local endpoint."""
from pathlib import Path
import argparse,json
ROOT=Path(__file__).resolve().parents[1]

def link(inventory: Path,manifest: Path,verify: bool):
    d=json.loads(inventory.read_text('utf-8-sig'))
    if isinstance(d,dict):
        if d.get('draft') or d.get('tag_name')!='resources-1.0.0':raise ValueError('not public resource release')
        d=d['assets']
    d=[item for item in d if item.get('name','') not in {f'YiShi-1.0.0-album-{k}.zip' for k in range(20,29)}]
    byname={r['name']:r for r in d}
    assert len(byname)==len(d)==40
    lines=[]; used=set();identities=set()
    for line in manifest.read_text(encoding='utf-8-sig').splitlines():
        parts=line.split('\t')
        if parts[0] not in ('file','wheel'):
            assert len(parts) in (4,5)
            key,name,total,sha=parts[:4]
            assert name=='YiShi-1.0.0-'+('core-online' if key=='core' else key)+'.zip'
            item=byname[name]
            assert item.get('state','uploaded')=='uploaded'
            assert int(total)==item.get('size',item.get('bytes'))
            assert 'sha256:'+sha==item.get('digest','sha256:'+item.get('sha256',''))
            assert type(item['id'])==int and 0<item['id']<2**63
            if 'browser_download_url' in item:
                assert item['browser_download_url']=='https://github.com/lechrqun/YiShi-Resources/releases/download/resources-1.0.0/'+name
            used.add(name); identities.add(item['id'])
            line='\t'.join(parts[:4]+[str(item['id'])])
        lines.append(line)
    assert set(byname)==used and len(identities)==40
    out='\n'.join(lines)+'\n'
    if verify:assert out==manifest.read_text('utf-8')
    else:manifest.write_text(out,encoding='utf-8',newline='\n')
    print('PASS 40 independent pinned GitHub files, lengths, SHA-256 and numeric fallback IDs')
if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('file',type=Path)
    p.add_argument('--check',action='store_true')
    p.add_argument('--manifest',type=Path,default=ROOT/'src/online-assets.tsv')
    a=p.parse_args();link(a.file,a.manifest,a.check)

