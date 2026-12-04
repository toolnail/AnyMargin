. "$PSScriptRoot/common.ps1"
if ($env:GITHUB_ACTIONS -ne 'true') {
    throw 'This script performs a real install and uninstall and is reserved for the disposable GitHub runner.'
}
$msi = @(Get-ChildItem -LiteralPath (Join-Path $Repo 'work/dist') -Filter '*.msi')
if ($msi.Count -ne 1) { throw 'Expected one staged MSI.' }
$directory = Join-Path $env:RUNNER_TEMP ('AnyMarginInstall-' + [guid]::NewGuid().ToString('N'))
$installLog = Join-Path $env:RUNNER_TEMP 'anymargin-install.log'
$uninstallLog = Join-Path $env:RUNNER_TEMP 'anymargin-uninstall.log'
function Invoke-Installer([string[]]$Flags) {
    $process = Start-Process -FilePath "$env:WINDIR/System32/msiexec.exe" -ArgumentList $Flags -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Windows Installer returned $($process.ExitCode)." }
}
$quoted = '"' + $msi[0].FullName + '"'
try {
    Invoke-Installer @('/i', $quoted, '/qn', '/norestart', ('INSTALLDIR="' + $directory + '"'), '/l*v', ('"' + $installLog + '"'))
    if (-not (Test-Path -LiteralPath (Join-Path $directory 'AnyMargin.exe'))) { throw 'The installed executable is missing.' }
    $saved = (Get-ItemProperty -LiteralPath 'HKCU:\Software\AnyMargin' -Name InstallPath).InstallPath
    if ($saved.TrimEnd('\') -ne $directory) { throw 'The installation directory was not saved.' }
    # Uninstall without passing INSTALLDIR, just as Windows Settings does.
    Invoke-Installer @('/x', $quoted, '/qn', '/norestart', '/l*v', ('"' + $uninstallLog + '"'))
    if (Test-Path -LiteralPath (Join-Path $directory 'AnyMargin.exe')) { throw 'Uninstall left the application executable.' }
    if (Get-ItemProperty -LiteralPath 'HKCU:\Software\AnyMargin' -Name InstallPath -ErrorAction SilentlyContinue) {
        throw 'Uninstall left the installation path in the registry.'
    }
}
catch {
    $failure = $_.Exception.Message
    Write-Output "::error title=Windows installer test::$failure"
    foreach ($log in @($installLog, $uninstallLog)) {
        if (Test-Path -LiteralPath $log) {
            # Surface the failed action and MSI error in the public check summary.
            # Keep the verbose log (including environment properties) on the runner.
            $details = Get-Content -LiteralPath $log | Where-Object {
                $_ -match '^(Action ended .*Return value 3|Error [0-9]+|Product: AnyMargin -- |Property\([SC]\): (WindowsBuild|VersionNT64) = [0-9]+$)'
            } | Select-Object -First 10
            foreach ($detail in $details) { Write-Output "::error title=MSI diagnostic::$detail" }
            Get-Content -LiteralPath $log | Select-String -Pattern 'Return value 3' -Context 14,3 | Write-Output
        }
    }
    throw
}
Write-Output 'PASS installation and removal on disposable Windows runner'
