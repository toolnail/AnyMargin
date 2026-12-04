[CmdletBinding()]
param([switch]$Desktop, [switch]$Clipboard, [switch]$Web, [switch]$LiveSite)
. "$PSScriptRoot/common.ps1"
$build = Join-Path $Repo ('work/test-' + [guid]::NewGuid().ToString('N'))
& "$PSScriptRoot/build.ps1" -OutputDirectory $build
$app = Join-Path $build 'AnyMargin.exe'
$test = Join-Path $build 'AnyMargin.Tests.exe'
Invoke-Compiler -Arguments @('/target:exe','/platform:x64',"/out:$test","/reference:$app", "$Repo/tests/Tests.cs")
$options = @()
if ($Desktop -or $Clipboard) { $options += '--desktop' }
if ($Clipboard) { $options += '--clipboard' }
if ($Web -and ($Desktop -or $Clipboard)) { $options += '--composer' }
& $test @options
if ($LASTEXITCODE -ne 0) { throw "Tests failed (exit $LASTEXITCODE)." }
if ($Desktop -or $Clipboard) {
    $smoke = Start-Process -FilePath $app -ArgumentList '--smoke' -WindowStyle Hidden -PassThru
    $null = $smoke.Handle
    if (-not $smoke.WaitForExit(15000)) { Stop-Process -Id $smoke.Id; throw 'WPF startup smoke timed out.' }
    if ($smoke.ExitCode -ne 0) { throw "WPF startup smoke failed (exit $($smoke.ExitCode))." }
    Write-Output 'PASS app startup and resource cleanup smoke'
}
if ($Web -or $LiveSite) {
    $flag = if ($LiveSite) { '--site-smoke' } else { '--web-smoke' }
    $stderr = Join-Path $build 'web-stderr.txt'
    $stdout = Join-Path $build 'web-stdout.txt'
    $start = @{ FilePath=$app; ArgumentList=$flag; WindowStyle='Hidden'; PassThru=$true;
        RedirectStandardError=$stderr; RedirectStandardOutput=$stdout }
    $probe = Start-Process @start
    $null = $probe.Handle
    if (-not $probe.WaitForExit(24000)) { Stop-Process -Id $probe.Id; throw 'WebView2 smoke timed out.' }
    Get-Content -LiteralPath $stdout,$stderr
    if ($probe.ExitCode -ne 0) { throw "WebView2 route failed (exit $($probe.ExitCode))." }
    Write-Output "PASS $flag with a disposable WebView2 profile"
}
