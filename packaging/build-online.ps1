# SPDX-License-Identifier: GPL-3.0-only
# Local only. Never creates a remote repository or publishes a release.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$Compiler,
    [ValidateSet('App','Lite','Call','Full')][string]$Default='Call',
    [ValidatePattern('^[a-zA-Z0-9][a-zA-Z0-9._-]{0,23}$')][string]$Revision='1.0.0'
)
$ErrorActionPreference='Stop'
$nsis=(Resolve-Path -LiteralPath $Compiler).Path
$dest=[IO.Path]::GetFullPath($OutputDirectory)
if ((Test-Path -LiteralPath $dest) -and @(Get-ChildItem -LiteralPath $dest -Force).Count -ne 0) {
    throw 'Select a new empty directory for this build.'
}
$root=Split-Path -Parent $PSScriptRoot
$win=Join-Path $dest 'Windows-x64'
[void][IO.Directory]::CreateDirectory($win)
Set-Content -LiteralPath (Join-Path $win 'preview.tag') -Value 'YiShi-1.0.0' -Encoding ascii
& "$root\build.ps1" -OutputDirectory $win
Copy-Item -LiteralPath "$root\notices" -Destination "$win\notices" -Recurse
Copy-Item -LiteralPath "$root\models.lock.json","$root\LICENSE","$root\packaging\使用说明.txt" -Destination $win
& "$PSScriptRoot\local-setup.ps1" -Source $win -TargetDir $dest -Compiler $nsis -Default $Default
Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $dest 'YiShi-Setup.exe')


# Carry the identity of the exact packaged binary into the next build's compiled history.
# Only the first-party build above can register an identity, never an installed target.
$index=Join-Path $root 'src\known-trials.tsv'
$exeHash=(Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $win '一式.exe')).Hash
if (-not (Select-String -LiteralPath (Join-Path $dest 'files.sha256') -Pattern ("^"+$exeHash+"  一式\.exe$") -Quiet)) {
    throw 'Installer payload does not match the build.'
}
if (-not (Select-String -LiteralPath $index -Pattern ("^"+$exeHash+"\t") -Quiet)) {
    Add-Content -LiteralPath $index -Encoding ascii -Value "$exeHash`t$Revision"
}
