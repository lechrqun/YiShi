# SPDX-License-Identifier: GPL-3.0-only
param([Parameter(Mandatory)][string]$Source,[Parameter(Mandatory)][string]$TargetDir,
      [Parameter(Mandatory)][string]$Compiler,[ValidateSet('App','Lite','Full','Call')][string]$Default='App')
$ErrorActionPreference='Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$src=(Resolve-Path -LiteralPath $Source).Path
$job=[IO.Path]::GetFullPath($TargetDir)
[void][IO.Directory]::CreateDirectory($job)
$target=Join-Path $job 'YiShi-Setup.exe'
$nsis=(Resolve-Path -LiteralPath $Compiler).Path
$files=@('一式.exe','bridge.py','glossary.tsv','learning.py','lessons.tsv','natural_zh.py','phrases.tsv','polyglot.py','say.py','translate.py','vision.py','voice.py','yishi-cpu.dll','yishi-vulkan.dll','LICENSE','models.lock.json','使用说明.txt')
$notes='Apache-2.0.txt','CC-BY-4.0.txt','CTranslate2-MIT.txt','Intel-OpenMP.txt','MOON.md','MSVC-runtime.txt','NSIS.txt','README.md','SMaLL-100-MIT.txt','Supertonic-3-OpenRAIL.txt','VOICE.md','WordNet-3.0.txt'
$files+=@($notes|ForEach-Object{"notices/$_"})
$files|ForEach-Object{ (Get-FileHash -LiteralPath (Join-Path $src $_)).Hash.ToLowerInvariant()+'  '+$_ } | Set-Content "$job\files.sha256" -Encoding utf8
$inc=@('SetOutPath "$Stage"')
foreach($f in $files){
 if($f -eq 'notices/Apache-2.0.txt'){$inc+='SetOutPath "$Stage\notices"'}
 $inc+='File "'+(Join-Path $src $f)+'"'
}
$inc+='SetOutPath "$Stage"'
$inc+='File "'+$job+'\files.sha256"'
$inc+='File "'+$src+'\preview.tag"'
$inc+=@(
'StrCpy $1 "$EXEDIR\YiShi"',
'FileOpen $2 "$Stage\preview.origin" w',
'FileWriteUTF16LE /BOM $2 "$1"',
'FileClose $2'
)
$inc|Set-Content "$job\input.nsh" -Encoding utf8BOM
& $nsis /INPUTCHARSET UTF8 /V3 "/DTARGET=$target" "/DPRESET=$Default" /DVERSION=1.0.0 "/DINSTALL_FILES=$job\input.nsh" 'packaging\SetupChoices.nsi' *> "$job\compile.log"
if($LASTEXITCODE -ne 0){Get-Content "$job\compile.log" -Tail 9;throw 'build'}
Get-Content "$job\compile.log" -Tail 5
(Get-Item -LiteralPath $target).Length

