[CmdletBinding()]
param([string]$DistDirectory, [string]$BuildDirectory)
. "$PSScriptRoot/common.ps1"
if (-not $DistDirectory) { $DistDirectory = Join-Path $Repo 'work/dist' }
if (-not $BuildDirectory) { $BuildDirectory = Join-Path $Repo 'work/build' }
$dist = (Resolve-Path -LiteralPath $DistDirectory).Path
$build = (Resolve-Path -LiteralPath $BuildDirectory).Path
$exeName = 'AnyMargin.exe'
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $build $exeName))
if ($info.ProductName -cne 'AnyMargin') { throw 'Unexpected executable product name.' }
$version = $info.ProductVersion
$scratch = Join-Path $Repo ('work/verify-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $scratch
$expected = @{}
foreach ($line in (Get-Content -LiteralPath (Join-Path $dist 'SHA256SUMS.txt'))) {
    if ($line -cmatch '^(?<hash>[a-f0-9]{64})  AnyMargin\.mp4$') {
        if ($expected.ContainsKey('demo')) { throw 'Duplicate video checksum.' }
        $expected['demo'] = Join-Path $dist 'AnyMargin.mp4'
        $hash = (Get-FileHash -LiteralPath $expected['demo']).Hash
        if ($hash -ne $Matches['hash'] -or $hash -ne (Get-FileHash -LiteralPath (Join-Path $Repo 'assets/AnyMargin.mp4')).Hash) {
            throw 'The release video differs from the project recording.'
        }
        continue
    }
    if ($line -cmatch '^(?<hash>[a-f0-9]{64})  AnyMargin-Setup\.msi$') {
        if ($expected.ContainsKey('setup.msi')) { throw 'Duplicate installer checksum.' }
        $expected['setup.msi'] = Join-Path $dist 'AnyMargin-Setup.msi'
        if ((Get-FileHash -LiteralPath $expected['setup.msi']).Hash -ne $Matches['hash']) { throw 'Installer checksum mismatch.' }
        continue
    }
    if ($line -cnotmatch '^(?<hash>[a-f0-9]{64})  (?<file>AnyMargin-(?<version>\d+\.\d+\.\d+)-(win-x64-(?<kind>portable\.zip)|(?<kind>source\.zip)))$') {
        throw 'Unexpected checksum entry.'
    }
    if ($Matches['version'] -ne $version) { throw 'Release filename and executable versions differ.' }
    if ($expected.ContainsKey($Matches['kind'])) { throw 'Duplicate checksum entry.' }
    $expected[$Matches['kind']] = Join-Path $dist $Matches['file']
    $actual = Get-FileHash -Algorithm SHA256 -LiteralPath $expected[$Matches['kind']]
    if ($actual.Hash -ne $Matches['hash']) { throw "Checksum mismatch for $($actual.Path)" }
}
if (!$expected['demo'] -or !$expected['portable.zip'] -or !$expected['setup.msi'] -or !$expected['source.zip']) { throw 'Missing release artifact.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$sourceFiles = @(Get-SourceFiles)
$zip = [IO.Compression.ZipFile]::OpenRead($expected['source.zip'])
try {
    if ($zip.Entries.Count -ne $sourceFiles.Count) { throw 'Unexpected source archive file count.' }
    foreach ($file in $sourceFiles) {
        $entry = $zip.GetEntry($file)
        if (!$entry) { throw "Source file missing from archive: $file" }
        $stream = $entry.Open()
        try { $hash = (Get-FileHash -InputStream $stream).Hash }
        finally { $stream.Dispose() }
        if ($hash -ne (Get-FileHash -LiteralPath (Join-Path $Repo $file)).Hash) { throw "Source mismatch for $file" }
    }
}
finally { $zip.Dispose() }
Expand-Archive -LiteralPath $expected['portable.zip'] -DestinationPath (Join-Path $scratch 'zip')
$payload = @{ AppExe=$exeName; AppConfig="$exeName.config"; LicenseFile='LICENSE';
    WebViewCore='Microsoft.Web.WebView2.Core.dll'; WebViewWpf='Microsoft.Web.WebView2.Wpf.dll';
    WebViewLoader='WebView2Loader.dll'; Notices='THIRD-PARTY-NOTICES.md' }
foreach ($file in $payload.Values) {
    $fromZip = Get-FileHash -LiteralPath (Join-Path $scratch "zip/$file")
    $original = Get-FileHash -LiteralPath (Join-Path $build $file)
    if ($fromZip.Hash -ne $original.Hash) { throw "Portable payload mismatch for $file" }
}

# Read the embedded media stream from the MSI database without installing the application.
$native = @'
using System;
using System.IO;
using System.Runtime.InteropServices;
namespace AnyMarginPackaging {
    public static class ExtractCabinet {
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] private static extern uint MsiOpenDatabase(string path, IntPtr mode, out uint database);
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] private static extern uint MsiDatabaseOpenView(uint database, string sql, out uint view);
        [DllImport("msi.dll")] private static extern uint MsiViewExecute(uint view, uint record);
        [DllImport("msi.dll")] private static extern uint MsiViewFetch(uint view, out uint record);
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] private static extern uint MsiRecordGetString(uint record, uint field, System.Text.StringBuilder value, ref uint size);
        [DllImport("msi.dll")] private static extern uint MsiRecordReadStream(uint record, uint field, byte[] buffer, ref uint size);
        [DllImport("msi.dll")] private static extern uint MsiCloseHandle(uint handle);
        private static void Check(uint result) { if (result != 0) throw new InvalidOperationException("MSI error " + result); }
        private static void Expect(uint database, string sql, string expected) {
            uint view = 0, record = 0;
            try {
                Check(MsiDatabaseOpenView(database, sql.Replace('|', (char)96), out view));
                Check(MsiViewExecute(view, 0));
                Check(MsiViewFetch(view, out record));
                var value = new System.Text.StringBuilder(256);
                uint size = (uint)value.Capacity;
                Check(MsiRecordGetString(record, 1, value, ref size));
                if (value.ToString() != expected) throw new InvalidOperationException("MSI metadata mismatch for " + sql);
            }
            finally {
                if (record != 0) MsiCloseHandle(record);
                if (view != 0) MsiCloseHandle(view);
            }
        }
        public static void Read(string path, string destination, string version) {
            uint database = 0, view = 0, record = 0;
            try {
                Check(MsiOpenDatabase(path, IntPtr.Zero, out database));
                Expect(database, "SELECT |Value| FROM |Property| WHERE |Property| = 'ProductName'", "AnyMargin");
                Expect(database, "SELECT |Value| FROM |Property| WHERE |Property| = 'ProductVersion'", version);
                Expect(database, "SELECT |Value| FROM |Property| WHERE |Property| = 'UpgradeCode'", "{A4A13DF2-D467-4DE6-8A7F-24F15783ED54}");
                Expect(database, "SELECT |VersionMax| FROM |Upgrade| WHERE |ActionProperty| = 'PREVIOUSVERSIONS'", version);
                Expect(database, "SELECT |FileName| FROM |File| WHERE |File| = 'AppExe'", "AnyMargin.exe");
                Expect(database, "SELECT |Name| FROM |Shortcut| WHERE |Shortcut| = 'AppShortcut'", "AnyMargin");
                Expect(database, "SELECT |DefaultDir| FROM |Directory| WHERE |Directory| = 'INSTALLDIR'", "AnyMargin");
                Check(MsiDatabaseOpenView(database, "SELECT |Data| FROM |_Streams| WHERE |Name| = 'payload.cab'".Replace('|', (char)96), out view));
                Check(MsiViewExecute(view, 0));
                Check(MsiViewFetch(view, out record));
                using (var output = File.Create(destination)) {
                    var buffer = new byte[8192];
                    for (;;) {
                        uint count = (uint)buffer.Length;
                        Check(MsiRecordReadStream(record, 1, buffer, ref count));
                        if (count == 0) break;
                        output.Write(buffer, 0, (int)count);
                    }
                }
            }
            finally {
                if (record != 0) MsiCloseHandle(record);
                if (view != 0) MsiCloseHandle(view);
                if (database != 0) MsiCloseHandle(database);
            }
        }
    }
}
'@
if (-not ('AnyMarginPackaging.ExtractCabinet' -as [type])) { Add-Type -TypeDefinition $native }
$cabinet = Join-Path $scratch 'payload.cab'
[AnyMarginPackaging.ExtractCabinet]::Read($expected['setup.msi'], $cabinet, $version)
$null = New-Item -ItemType Directory -Path (Join-Path $scratch 'cab')
& "$env:WINDIR/System32/expand.exe" "$cabinet" '-F:*' (Join-Path $scratch 'cab') | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Cabinet extraction failed.' }
foreach ($pair in $payload.GetEnumerator()) {
    $fromCab = Get-FileHash -LiteralPath (Join-Path $scratch "cab/$($pair.Key)")
    $original = Get-FileHash -LiteralPath (Join-Path $build $pair.Value)
    if ($fromCab.Hash -ne $original.Hash) { throw "MSI payload mismatch for $($pair.Value)" }
}
# Open a read-only installer session and run only the registry search. Exercise
# the actual packaged launch condition without installing anything on this PC.
$installer = New-Object -ComObject WindowsInstaller.Installer
$installer.UILevel = 2
$session = $installer.OpenPackage($expected['setup.msi'], 1)
if ($session.DoAction('AppSearch') -ne 1) { throw 'Windows build search failed.' }
$nativeBuild = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').CurrentBuildNumber
if ($session.Property('DETECTEDWINDOWSBUILD') -ne $nativeBuild) { throw 'MSI did not detect the native Windows build.' }
$db = $installer.OpenDatabase($expected['setup.msi'], 0)
$view = $db.OpenView('SELECT `Condition` FROM `LaunchCondition`')
$view.Execute()
$condition = $null
while ($row = $view.Fetch()) {
    if ($row.StringData(1) -match 'DETECTEDWINDOWSBUILD') { $condition = $row.StringData(1) }
}
$view.Close()
if (!$condition) { throw 'Missing Windows version check.' }
$session.Property('Installed') = ''
foreach ($case in @(@('9600',0), @('19044',0), @('19045',1), @('20348',1), @('22631',1))) {
    $session.Property('DETECTEDWINDOWSBUILD') = $case[0]
    if ($session.EvaluateCondition($condition) -ne $case[1]) { throw "Unexpected launch condition for build $($case[0])." }
}
Write-Output 'PASS source archive, portable ZIP, MSI identity, OS detection, upgrade metadata, embedded cabinet, and SHA-256 checksums'
