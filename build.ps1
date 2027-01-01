# SPDX-License-Identifier: GPL-3.0-only
# Copyright (C) 2026 YiShi contributors
param([switch]$Dev,[switch]$WithMotion, [switch]$Console, [string]$Entry="YiShi.Program", [string]$OutputDirectory="app", [string]$WebViewSdk="")
$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$OutputDirectory=(Resolve-Path -LiteralPath $OutputDirectory).Path
$net="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$win="$env:SystemRoot\System32\WinMetadata"
$refs=@('Accessibility','System.Security','System.Drawing','System.Windows.Forms','System.Runtime.WindowsRuntime','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Runtime.InteropServices','System.Collections','System.Threading.Tasks','System.Web.Extensions','System.IO.Compression','System.IO.Compression.FileSystem','System.Xaml','WPF\UIAutomationClient','WPF\UIAutomationTypes','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase')| ForEach-Object { "/r:$net\$_.dll" }
$refs+=@('Foundation','Globalization','Media','Graphics','Storage','ApplicationModel')| ForEach-Object { "/r:$win\Windows.$_.winmd" }
$type=if($Console){'exe'}else{'winexe'}
$file=if($Dev){'YiShi.Dev'}else{'一式'}
$argsList=@("/target:$type","/main:$Entry","/out:$OutputDirectory\$file.exe",'/win32manifest:src\app.manifest','/resource:src\listening-room.txt,YiShi.ListeningRoom')

if($Dev -and $WithMotion){
$portraitFiles=@(0..9|ForEach-Object{
    $source="src\Portraits\$_.png"
    if(!(Test-Path -LiteralPath $source -PathType Leaf)){throw "Missing portrait $source"}
    "/resource:$source,YiShi.Portrait.$_.png"
})
$argsList+=$portraitFiles
$argsList+='/resource:src\SnowLetter.wav,YiShi.SnowLetter.wav'
$argsList+=@('/resource:src\MoonBrush.png,YiShi.MoonBrush.png','/resource:src\MoonGrove.png,YiShi.MoonGrove.png','/resource:src\lroc_color_2k.jpg,YiShi.lroc_color_2k.jpg','/resource:src\ldem_4_uint.tif,YiShi.ldem_4_uint.tif','/resource:src\RiverScroll.png,YiShi.RiverScroll.png','/resource:src\Traveller.png,YiShi.Traveller.png')
foreach($piece in 'PineShore','Vermilion','SwordFittings','InkCloud','RainGorge','Sever','LongShou','CloudGap','DragonScale','Talon'){
    $argsList+="/resource:src\$piece.png,YiShi.$piece.png"
}
foreach($piece in 'NightMuse','FloraMuse'){
    $argsList+="/resource:src\$piece.png,YiShi.$piece.png"
}
}
if(Test-Path src\Catalog){
    foreach($item in Get-ChildItem src\Catalog\*.png){
        $argsList+="/resource:$($item.FullName),YiShi.Catalog.$($item.Name)"
    }
}
$argsList+='/resource:src\online-assets.tsv,YiShi.online'
$argsList+='/resource:src\ui.tsv,YiShi.ui'
$argsList+='/resource:src\known-trials.tsv,YiShi.trials'
if(Test-Path src\resource-index.tsv){$argsList+='/resource:src\resource-index.tsv,YiShi.resources'}
if(Test-Path src\wand.ico){ $argsList+='/win32icon:src\wand.ico' }
if($Dev){ $argsList+='/define:DEV' }
$src=@(Get-ChildItem src\*.cs | ForEach-Object FullName)
if($Dev){ $src+=@(Get-ChildItem tests\*.dev.cs | ForEach-Object FullName) }
if($Dev -and $Entry -eq 'YiShi.WebChat'){
    $sdk=(Resolve-Path -LiteralPath $WebViewSdk).Path
    $src+=(Resolve-Path tests\WebChat.cs).Path
    foreach($lib in 'Core','WinForms'){
        $assembly="$sdk\lib\net462\Microsoft.Web.WebView2.$lib.dll"
        $refs+="/r:$assembly"
        Copy-Item -LiteralPath $assembly -Destination $OutputDirectory -Force
    }
    Copy-Item -LiteralPath "$sdk\runtimes\win-x64\native\WebView2Loader.dll" -Destination $OutputDirectory -Force
}
if(-not ("YiShiShaderBuild" -as [type])){
    Add-Type -Path (Resolve-Path -LiteralPath "packaging\ShaderBuild.cs").Path
}
$shaderStage=Join-Path ([IO.Path]::GetTempPath()) ("YiShi-build-"+[Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $shaderStage | Out-Null
try {
    foreach($effect in "Lunar","Mirror"){
        foreach($fn in "Scene","Develop"){
            $resource=if($effect -eq "Lunar"){"$fn.cso"}else{"$effect.$fn.cso"}
            $output=Join-Path $shaderStage $resource
            [YiShiShaderBuild]::Compile("$PSScriptRoot\src\$effect.hlsl",$fn,$output)
            $argsList+="/resource:$output,YiShi.$resource"
        }
    }
    $output=Join-Path $shaderStage "Swords.cso"
    [YiShiShaderBuild]::Compile("$PSScriptRoot\src\Swords.hlsl","Paint",$output)
    $argsList+="/resource:$output,YiShi.Swords.cso"
    if($Dev){
        # The larger test suite can exceed the Windows command-line limit in a deep checkout.
        $response=Join-Path $shaderStage 'dev-sources.rsp'
        try {
            [IO.File]::WriteAllLines($response,[string[]]@($src | ForEach-Object { '"'+$_+'"' }),[Text.UTF8Encoding]::new($true))
            & "$net\csc.exe" /nologo /optimize+ /unsafe /platform:x64 /codepage:65001 @refs @argsList "@$response"
        } finally {
            if (Test-Path -LiteralPath $response) { Remove-Item -LiteralPath $response -Force }
        }
    } else {
        & "$net\csc.exe" /nologo /optimize+ /unsafe /platform:x64 /codepage:65001 @refs @argsList @src
    }
    if($LASTEXITCODE -ne 0){ throw "C# build failed" }
} finally {
    foreach($fn in "Scene","Develop","Mirror.Scene","Mirror.Develop","Swords"){
        $output=Join-Path $shaderStage "$fn.cso"
        if(Test-Path -LiteralPath $output){Remove-Item -LiteralPath $output -Force}
    }
    [IO.Directory]::Delete($shaderStage,$false)
}
foreach($lib in 'yishi-cpu.dll','yishi-vulkan.dll'){
    $native=Join-Path "$PSScriptRoot\packaging\runtime" $lib
    if(!(Test-Path -LiteralPath $native)){
        if($Dev){continue}
        throw "Build the native runtime first (docs\GPU.md)"
    }
    $expected=(Get-FileHash -LiteralPath $native -Algorithm SHA256).Hash.ToLowerInvariant()
    if(!(Select-String -LiteralPath "$PSScriptRoot\src\natural_zh.py" -SimpleMatch $expected -Quiet)){throw "Unpinned backend $lib"}
    Copy-Item -LiteralPath $native -Destination $OutputDirectory -Force
}
Get-ChildItem -Path src\*.py,src\*.tsv -Exclude resource-index.tsv,interface.tsv,online-assets.tsv,ui.tsv,known-trials.tsv | Copy-Item -Destination $OutputDirectory -Force
if($WithMotion){& "$PSScriptRoot\packaging\CopyMotion.ps1" -Destination $OutputDirectory}
Write-Output (Resolve-Path -LiteralPath "$OutputDirectory\$file.exe").Path
