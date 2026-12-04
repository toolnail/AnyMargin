[CmdletBinding()]
param()
. "$PSScriptRoot/common.ps1"
& "$PSScriptRoot/build.ps1"
$exe = Join-Path $Repo 'work/build/AnyMargin.exe'
& $exe
