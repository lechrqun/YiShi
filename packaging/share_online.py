# SPDX-License-Identifier: GPL-3.0-only
"""Package distributions with the corresponding source. No network or upload."""
import argparse, hashlib, json, os, plistlib, zipfile
from pathlib import Path
R=Path(__file__).resolve().parents[1]
def digest(f):
    with f.open('rb') as h:return hashlib.file_digest(h,'sha256').hexdigest()
def code_paths(mac=False):
    common=['LICENSE','models.lock.json','docs/联网版.md','packaging/share_online.py',
            'packaging/link_assets.py','src/online-assets.tsv','src/resource-index.tsv','notices/*']
    mac_files=['mac/*.go','mac/go.*','mac/*.py','mac/*.json','mac/YiShi.icns',
               'mac/embedded/*','mac/voice/*.py','mac/voice/*.cpp','mac/voice/*.json',
               'src/StudyPhrases.cs','src/translate.py','src/glossary.tsv','src/lessons.tsv','src/phrases.tsv','src/voice.py',
               'tests/mac_native_inventory.py','tests/isolated_trial/mac-player.cjs']
    windows=['README.md','docs/*.md','docs/*.tsv','docs/images/*.png','docs/images/*.svg','tests/*.py','build.ps1','packaging/build-voice-backends.ps1','packaging/voice-vulkan.cpp','docs/GPU.md','src/*.cs','src/*.py','src/*.hlsl','src/*.txt','src/*.ico','src/*.tsv','src/*.manifest',
             'src/Catalog/*.png','packaging/使用说明.txt','packaging/ShaderBuild.cs','packaging/build-online.ps1',
             'packaging/local-setup.ps1','packaging/make-update.ps1','packaging/SetupChoices.nsi','packaging/netassets.py','packaging/pinned-runtime.json',
             'tests/*.dev.cs','tests/call_digits.py','tests/greeting_v.py','tests/greeting_call_v.py','tests/reader_v.py','tests/screen_english.py','tests/lesson_timbre.py','tests/adapter_policy.py','tests/compute_policy.py','tests/pause_checks.py','tests/stream_timing.py','tests/online_runtime.py','tests/rail_departure.py','tests/isolated_trial/Test.cs','tests/isolated_trial/WinTest.cs','tests/isolated_trial/isolated.py']
    files=set()
    for pat in common+(mac_files if mac else windows):
        found={p for p in R.glob(pat) if p.is_file() and not p.is_symlink()}
        if not found: raise ValueError('Missing required source '+pat)
        files.update(found)
    for p in sorted(files):
        if p.suffix in ('.dll','.exe','.zip','.pyc','.pdb') or not p.resolve().is_relative_to(R):raise ValueError('Unexpected binary')
        name=p.relative_to(R).as_posix()
        if name=='mac/share_trial.py':continue
        yield name,p
def codezip(target,mac=False):
    target.parent.mkdir(parents=True,exist_ok=True)
    with zipfile.ZipFile(target,'x',compression=zipfile.ZIP_DEFLATED,compresslevel=8) as z:
        for name,f in code_paths(mac):z.write(f,name)
        if mac:z.writestr('README.md',(R/'docs/联网版.md').read_bytes())
    return target
def inspect(zpath,kind):
    with zipfile.ZipFile(zpath) as z:
        files=z.namelist()
        assert len(files)==len(set(files)) and not z.testzip()
        assert not any(s.startswith(('Resources/','Mac资源/','画册/')) or '五测画册' in s or '六测画册' in s or 'options.json' in s or 'preview.source' in s for s in files)
        if kind=='win':
            assert set(files)=={'YiShi-Setup.exe','使用说明.txt','Source/YiShi-Code.zip','SHA256SUMS'}
            assert z.read('YiShi-Setup.exe')[:2]==b'MZ'
        if kind.startswith('mac-'):
            assert (z.getinfo('一式.app/Contents/MacOS/YiShi').external_attr>>16)&0o111==0o111
            assert len([k for k in files if '/Resources/YiShi-1.0.0-mac-voice-' in k])==1
            assert ('一式.app/Contents/Resources/YiShi-1.0.0-mac-voice-'+kind[4:]+'.zip') in files
    print(kind,zpath.name,zpath.stat().st_size,digest(zpath))
def pack_windows(root):
    exe=root/'YiShi-Setup.exe'
    if not 600000<exe.stat().st_size<16000000:raise ValueError('Unexpected installer size')
    code=codezip(root/'Source'/'YiShi-Code.zip')
    inspect(code,'source')
    zipdir=root/'发给朋友';zipdir.mkdir(exist_ok=True)
    dst=zipdir/'YiShi-Online-Win64.zip'
    with zipfile.ZipFile(dst,'x',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
        z.write(exe,exe.name)
        z.write(code,'Source/'+code.name)
        z.write(R/'packaging/使用说明.txt','使用说明.txt')
        z.writestr('SHA256SUMS',digest(exe)+'  '+exe.name+'\n'+digest(code)+'  Source/'+code.name+'\n')
    inspect(dst,'win')
def pack_mac(root,apps):
    base=root/'Mac试用';base.mkdir(exist_ok=True)
    code=codezip(root/'Source'/'YiShi-Mac-Code.zip',True)
    inspect(code,'source-mac')
    pins=json.loads((R/'mac/voice/pins.json').read_text('utf8'))
    for arch,label,key in [('arm64','Apple 芯片','Apple-Silicon'),('x86_64','Intel','Intel')]:
        folder=apps/label/'一式.app'
        exe=folder/'Contents/MacOS/YiShi'
        pl=plistlib.loads((folder/'Contents/Info.plist').read_bytes())
        assert pl['CFBundleIdentifier'].endswith('.trial6') and pl['CFBundleExecutable']==exe.name
        reader=pins['reader-'+arch][0]
        assert digest(folder/'Contents/Resources'/reader['name'])==reader['sha']
        archive=base/('YiShi-Online-Mac-'+key+'.zip')
        with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED,compresslevel=7) as z:
            for f in sorted(folder.rglob('*')):
                if f.is_symlink():raise ValueError('unexpected bundle link')
                if f.is_dir():continue
                info=zipfile.ZipInfo(f.relative_to(folder.parent).as_posix())
                info.create_system=3;info.external_attr=((0o100755 if f==exe else 0o100644)<<16)
                info.compress_type=zipfile.ZIP_DEFLATED
                z.writestr(info,f.read_bytes())
            z.writestr('使用说明.txt',('\ufeff一式 1.0.0 · 六测联网版 · macOS 13+ · '+label+'\n\n'
               '影片预译的音频组件要求 macOS 13.4 或以上。先解压，再将一式.app 放入“应用程序”。这是本地开发试用版，未完成 Apple 开发者签名和公证，系统可能阻止打开。请保留系统保护。\n'
               '首次打开可试译和使用系统语音。在资源管理选择轻量中英、影片预译或全部可用组件。会优先检查本地文件，缺少时经 GitHub、PyPI 获取并校验。断开后可在相同位置重试。\n'
               '单独的朗读辅助程序随应用提供，不含模型或私人音视频。Mac 与 Windows 功能范围不同。此包已在 Windows 交叉构建核查，未在 Mac 真机验收。\n'
               '源代码位于 Source/YiShi-Mac-Code.zip，许可 GPL-3.0-only。第三方组件各自适用随附许可。\n').encode('utf8'))
            z.write(code,'Source/'+code.name)
        inspect(archive,'mac-'+arch)
if __name__=='__main__':
    ap=argparse.ArgumentParser()
    ap.add_argument('root',type=Path)
    ap.add_argument('--windows',action='store_true')
    ap.add_argument('--mac',type=Path)
    a=ap.parse_args()
    if a.windows:pack_windows(a.root)
    if a.mac:pack_mac(a.root,a.mac)

