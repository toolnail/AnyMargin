. "$PSScriptRoot/common.ps1"
$compiler = Get-Roslyn
$references = @(Get-FrameworkReferences)
Write-Output "Ready to build with $compiler"
Write-Output "Found $($references.Count) .NET Framework references."
