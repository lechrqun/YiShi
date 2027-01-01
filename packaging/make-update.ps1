# SPDX-License-Identifier: GPL-3.0-only
# Local signing only. No uploading, publishing or changing the private key.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Build,[Parameter(Mandatory)][string]$OutputDirectory,
      [Parameter(Mandatory)][string]$PrivateKey)
$ErrorActionPreference='Stop'
$stage=(Resolve-Path -LiteralPath (Join-Path $Build 'Windows-x64')).Path
$version=[Reflection.AssemblyName]::GetAssemblyName((Join-Path $stage '一式.exe')).Version.ToString(3)
$tag="v$version"
$target=[IO.Path]::GetFullPath($OutputDirectory)
if(Test-Path -LiteralPath $target){throw 'Use a new destination.'}
$key=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($PrivateKey),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
$rsa=[Security.Cryptography.RSACryptoServiceProvider]::new()
$rsa.PersistKeyInCsp=$false
try{
 $rsa.ImportCspBlob($key)
 $appKey=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClientRelease.cs'))
 if(!$appKey.Contains($rsa.ToXmlString($false))){throw 'Signing key does not match the client.'}
 $manifest=Join-Path $Build 'files.sha256'
 $entries=@{}
 foreach($line in [IO.File]::ReadAllLines($manifest)){
  if($line -notmatch '^([a-f0-9]{64})  ((?:notices/)?[^/\\:]+)$'){throw 'Unexpected entry'}
  $h=$Matches[1]; $name=$Matches[2]; $src=Join-Path $stage $name
  if((Get-FileHash -LiteralPath $src).Hash -ne $h){throw 'Build changed'}
  $entries.Add($name,$src)
 }
 $entries.Add('files.sha256',$manifest)
 $entries.Add('preview.tag',(Join-Path $stage 'preview.tag'))
 [void][IO.Directory]::CreateDirectory($target)
 $zip=Join-Path $target 'YiShi-Windows-x64.update.zip'
 $pack=[IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
 try{foreach($name in ($entries.Keys|Sort-Object)){
   [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($pack,$entries[$name],$name)
 }}finally{$pack.Dispose()}
 $digest=(Get-FileHash -LiteralPath $zip).Hash.ToLowerInvariant()
 $message=[Text.Encoding]::UTF8.GetBytes("YiShi/Windows-x64"+[char]10+$tag+[char]10+$digest)
 $sig=$rsa.SignData($message,'SHA256')
 if(!$rsa.VerifyData($message,'SHA256',$sig)){throw 'Signature check failed.'}
 [IO.File]::WriteAllBytes($zip+'.sig',$sig)
 Write-Output "Verified local update for $tag. No files uploaded."
}finally{[Array]::Clear($key,0,$key.Length);$rsa.Dispose()}
