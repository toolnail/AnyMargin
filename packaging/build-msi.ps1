# Authors a per-user package from standard MSI tables and an embedded cabinet.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$BuildDirectory,
    [Parameter(Mandatory)][string]$Destination,
    [Parameter(Mandatory)][string]$Version
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$native = @'
using System;
using System.Runtime.InteropServices;
namespace AnyMarginPackaging {
    public static class Msi {
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] public static extern uint MsiOpenDatabase(string path, IntPtr mode, out uint database);
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] public static extern uint MsiDatabaseImport(uint database, string folder, string file);
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] public static extern uint MsiDatabaseOpenView(uint database, string sql, out uint view);
        [DllImport("msi.dll")] public static extern uint MsiCreateRecord(uint count);
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] public static extern uint MsiRecordSetString(uint record, uint field, string value);
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] public static extern uint MsiRecordSetStream(uint record, uint field, string file);
        [DllImport("msi.dll")] public static extern uint MsiViewExecute(uint view, uint record);
        [DllImport("msi.dll")] public static extern uint MsiDatabaseCommit(uint database);
        [DllImport("msi.dll")] public static extern uint MsiCloseHandle(uint handle);
    }
}
'@
if (-not ('AnyMarginPackaging.Msi' -as [type])) { Add-Type -TypeDefinition $native }

function Confirm-MsiResult {
    param([uint32]$Code, [string]$Action)
    if ($Code -ne 0) { throw "MSI $Action failed (Win32 code $Code)." }
}

function Import-Table {
    param([string]$Name, [string]$Columns, [string]$Types, [string]$Keys, [string[]]$Rows)
    $fileName = "$Name.idt"
    $lines = @($Columns, $Types, "$Name|$Keys") + $Rows
    [IO.File]::WriteAllLines((Join-Path $scratch $fileName), ($lines -replace '\|', [string][char]9), [Text.Encoding]::ASCII)
    Confirm-MsiResult ([AnyMarginPackaging.Msi]::MsiDatabaseImport($database, $scratch, $fileName)) "import of $Name"
}

if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'The installer requires a three-part release version.' }
$packageName = 'AnyMargin'
$exeName = 'AnyMargin.exe'
$description = 'A universal AI sidebar for the document readers and editors you already use.'
# Keep the original upgrade family so Windows can remove earlier per-user packages.
$upgradeCode = '{A4A13DF2-D467-4DE6-8A7F-24F15783ED54}'
# The renamed executable, target directory and registry key require a new component ID.
# Keep this ID for subsequent versions while its key path stays the same.
$componentCode = '{7C8893E0-AFE9-4112-8211-14059FC03E2B}'
$hash = [Security.Cryptography.SHA256]::Create()
try { $digest = $hash.ComputeHash([Text.Encoding]::ASCII.GetBytes("$upgradeCode/$Version/x64")) }
finally { $hash.Dispose() }
$productCode = [guid]::new([byte[]]$digest[0..15]).ToString('B').ToUpperInvariant()
$packageCode = [guid]::NewGuid().ToString('B').ToUpperInvariant()
$scratch = Join-Path ([IO.Path]::GetDirectoryName($Destination)) ('msi-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $scratch
$staged = Join-Path $scratch 'package.msi'
$cabinet = Join-Path $scratch 'payload.cab'
[uint32]$database = 0
[uint32]$view = 0
[uint32]$record = 0
try {
    $payload = @(
        @{ Id = 'AppExe'; File = $exeName; Version = "$Version.0" },
        @{ Id = 'AppConfig'; File = "$exeName.config"; Version = '' },
        @{ Id = 'LicenseFile'; File = 'LICENSE'; Version = '' },
        @{ Id = 'WebViewCore'; File = 'Microsoft.Web.WebView2.Core.dll'; Version = '1.0.2903.40' },
        @{ Id = 'WebViewWpf'; File = 'Microsoft.Web.WebView2.Wpf.dll'; Version = '1.0.2903.40' },
        @{ Id = 'WebViewLoader'; File = 'WebView2Loader.dll'; Version = '1.0.2903.40' },
        @{ Id = 'Notices'; File = 'THIRD-PARTY-NOTICES.md'; Version = '' }
    )
    $ddf = @('.OPTION EXPLICIT','.Set Cabinet=ON','.Set Compress=ON','.Set CompressionType=MSZIP',
        '.Set CabinetNameTemplate=payload.cab', '.Set DiskDirectoryTemplate=.', '.Set MaxDiskSize=0',
        '.Set InfFileName=NUL','.Set RptFileName=NUL')
    foreach ($file in $payload) {
        Copy-Item -LiteralPath (Join-Path $BuildDirectory $file.File) -Destination (Join-Path $scratch $file.File)
        $ddf += ('"{0}" {1}' -f $file.File, $file.Id)
    }
    $directive = Join-Path $scratch 'payload.ddf'
    [IO.File]::WriteAllLines($directive, $ddf, [Text.Encoding]::Default)
    Push-Location -LiteralPath $scratch
    try {
        & "$env:WINDIR/System32/makecab.exe" /F payload.ddf | Out-Null
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $cabinet)) { throw 'makecab failed.' }
    }
    finally { Pop-Location }

    Confirm-MsiResult ([AnyMarginPackaging.Msi]::MsiOpenDatabase($staged, [IntPtr]3, [ref]$database)) 'open'
    Import-Table _SummaryInformation 'PropertyId|Value' 'i2|l255' 'PropertyId' @(
        '1|1252', '2|Installation Database', "3|$packageName", "4|$packageName contributors",
        '5|Installer,MSI,Database', '7|x64;1033', "9|$packageCode", '14|500', '15|10', '18|Windows Installer'
    )
    Import-Table Property 'Property|Value' 's72|l0' 'Property' @(
        "ProductCode|$productCode", "UpgradeCode|$upgradeCode", "ProductName|$packageName", "ProductVersion|$Version",
        'ProductLanguage|1033', "Manufacturer|$packageName contributors", "ARPCOMMENTS|$description",
        'MSIINSTALLPERUSER|1', 'ALLUSERS|2', 'ARPNOMODIFY|1',
        'SecureCustomProperties|PREVIOUSVERSIONS;NEWERVERSION;DETECTEDWINDOWSBUILD;INSTALLDIR'
    )
    Import-Table Directory 'Directory|Directory_Parent|DefaultDir' 's72|S72|l255' 'Directory' @(
        'TARGETDIR||SourceDir', 'LocalAppDataFolder|TARGETDIR|.', 'UserPrograms|LocalAppDataFolder|Programs',
        'INSTALLDIR|UserPrograms|AnyMargin',
        'ProgramMenuFolder|TARGETDIR|.'
    )
    Import-Table Component 'Component|ComponentId|Directory_|Attributes|Condition|KeyPath' 's72|S38|s72|i2|S255|S72' 'Component' @(
        "App|$componentCode|INSTALLDIR|260||InstalledMarker"
    )
    Import-Table Registry 'Registry|Root|Key|Name|Value|Component_' 's72|i2|l255|L255|L0|s72' 'Registry' @(
        'InstalledMarker|1|Software\AnyMargin|InstallPath|[INSTALLDIR]|App'
    )
    Import-Table Feature 'Feature|Feature_Parent|Title|Description|Display|Level|Directory_|Attributes' 's38|S38|L64|L255|I2|i2|S72|i2' 'Feature' @(
        "Main||$packageName|$description|1|1|INSTALLDIR|0"
    )
    Import-Table FeatureComponents 'Feature_|Component_' 's38|s72' 'Feature_|Component_' @('Main|App')
    $sequence = 0
    $files = foreach ($item in $payload) {
        $sequence++
        $length = (Get-Item -LiteralPath (Join-Path $BuildDirectory $item.File)).Length
        "$($item.Id)|App|$($item.File)|$length|$($item.Version)||16384|$sequence"
    }
    Import-Table File 'File|Component_|FileName|FileSize|Version|Language|Attributes|Sequence' 's72|s72|l255|i4|S72|S20|I2|i2' 'File' $files
    Import-Table Media 'DiskId|LastSequence|DiskPrompt|Cabinet|VolumeLabel|Source' 'i2|i2|L64|S255|S32|S72' 'DiskId' @("1|$sequence||#payload.cab||")
    $shortcutColumns = 'Shortcut|Directory_|Name|Component_|Target|Arguments|Description|Hotkey|Icon_|IconIndex|ShowCmd|WkDir|DisplayResourceDLL|DisplayResourceId|DescriptionResourceDLL|DescriptionResourceId'
    Import-Table Shortcut $shortcutColumns 's72|s72|l128|s72|s72|S255|L255|I2|S72|I2|I2|S72|S255|I2|S255|I2' 'Shortcut' @(
        "AppShortcut|ProgramMenuFolder|$packageName|App|[#AppExe]||$description|||||INSTALLDIR||||"
    )
    Import-Table Upgrade 'UpgradeCode|VersionMin|VersionMax|Language|Attributes|Remove|ActionProperty' 's38|S20|S20|S255|i4|S255|s72' 'UpgradeCode|VersionMin|VersionMax|Language|Attributes' @(
        "$upgradeCode||$Version||0||PREVIOUSVERSIONS",
        "$upgradeCode|$Version|||2||NEWERVERSION"
    )
    # MSI can report the compatibility build 9600 on newer Windows releases.
    # Read the native build number before evaluating the minimum OS requirement.
    # AppSearch queries this table even for a registry-only search. Restore
    # the actual per-user destination on maintenance and uninstall, when the
    # original command-line INSTALLDIR is no longer available.
    Import-Table Signature 'Signature|FileName|MinVersion|MaxVersion|MinSize|MaxSize|MinDate|MaxDate|Languages' 's72|s255|S20|S20|I4|I4|I4|I4|S255' 'Signature' @()
    Import-Table RegLocator 'Signature_|Root|Key|Name|Type' 's72|i2|s255|S255|I2' 'Signature_' @(
        'NativeBuild|2|SOFTWARE\Microsoft\Windows NT\CurrentVersion|CurrentBuildNumber|18',
        'SavedInstallPath|1|Software\AnyMargin|InstallPath|18'
    )
    Import-Table AppSearch 'Property|Signature_' 's72|s72' 'Property|Signature_' @(
        'DETECTEDWINDOWSBUILD|NativeBuild','INSTALLDIR|SavedInstallPath'
    )
    Import-Table LaunchCondition 'Condition|Description' 's255|l255' 'Condition' @(
        'Installed OR (VersionNT64 AND DETECTEDWINDOWSBUILD >= 19045)|Windows 10 version 22H2 or Windows 11 x64 is required.',
        'NOT NEWERVERSION OR Installed|A newer AnyMargin version is already installed.'
    )
    # During full or reduced UI installations, Windows Installer runs these
    # searches on the client and skips them on the server.
    $preflight = @('FindRelatedProducts||25','AppSearch||50','LaunchConditions||100')
    Import-Table InstallUISequence 'Action|Condition|Sequence' 's72|S255|I2' 'Action' (
        $preflight + @('ExecuteAction||1300','SetupComplete|UILevel = 5 AND NOT Installed|-1')
    )
    Import-Table Dialog 'Dialog|HCentering|VCentering|Width|Height|Attributes|Title|Control_First|Control_Default|Control_Cancel' 's72|i2|i2|i2|i2|I4|L128|s50|S50|S50' 'Dialog' @(
        'SetupComplete|50|50|310|107|3|AnyMargin Setup|Finish|Finish|Finish'
    )
    Import-Table Control 'Dialog_|Control|Type|X|Y|Width|Height|Attributes|Property|Text|Control_Next|Help' 's72|s50|s20|i2|i2|i2|i2|I4|S50|L0|S50|L50' 'Dialog_|Control' @(
        'SetupComplete|Message|Text|16|16|278|46|3||AnyMargin is installed. To open it, search for AnyMargin in the Windows Start menu.||',
        'SetupComplete|Finish|PushButton|238|76|56|17|3||&Finish|Finish|'
    )
    Import-Table ControlEvent 'Dialog_|Control_|Event|Argument|Condition|Ordering' 's72|s50|s50|l255|S255|I2' 'Dialog_|Control_|Event|Argument|Condition' @(
        'SetupComplete|Finish|EndDialog|Return|1|1'
    )
    Import-Table InstallExecuteSequence 'Action|Condition|Sequence' 's72|S255|I2' 'Action' @(
        $preflight + @('CostInitialize||800','FileCost||900','CostFinalize||1000',
        'InstallValidate||1400','InstallInitialize||1500','RemoveExistingProducts||1510','ProcessComponents||1600',
        'UnpublishFeatures||1800','RemoveRegistryValues||2600','RemoveShortcuts||3200','RemoveFiles||3500',
        'InstallFiles||4000','CreateShortcuts||4500','WriteRegistryValues||5000','RegisterUser||6000',
        'RegisterProduct||6100','PublishFeatures||6300','PublishProduct||6400','InstallFinalize||6600')
    )

    $query = 'INSERT INTO {0}_Streams{0} ({0}Name{0}, {0}Data{0}) VALUES (?, ?)' -f [char]96
    Confirm-MsiResult ([AnyMarginPackaging.Msi]::MsiDatabaseOpenView($database, $query, [ref]$view)) 'open stream table'
    $record = [AnyMarginPackaging.Msi]::MsiCreateRecord(2)
    if ($record -eq 0) { throw 'Unable to allocate an MSI record.' }
    Confirm-MsiResult ([AnyMarginPackaging.Msi]::MsiRecordSetString($record, 1, 'payload.cab')) 'name cabinet'
    Confirm-MsiResult ([AnyMarginPackaging.Msi]::MsiRecordSetStream($record, 2, $cabinet)) 'load cabinet'
    Confirm-MsiResult ([AnyMarginPackaging.Msi]::MsiViewExecute($view, $record)) 'embed cabinet'
    Confirm-MsiResult ([AnyMarginPackaging.Msi]::MsiDatabaseCommit($database)) 'commit'
}
finally {
    foreach ($handle in @($record, $view, $database)) {
        if ($handle -ne 0) { $null = [AnyMarginPackaging.Msi]::MsiCloseHandle($handle) }
    }
}
if (-not (Test-Path -LiteralPath $staged)) { throw 'MSI database was not built.' }
Move-Item -LiteralPath $staged -Destination $Destination -Force
Get-ChildItem -LiteralPath $scratch -File | ForEach-Object { Remove-Item -LiteralPath $_.FullName }
Remove-Item -LiteralPath $scratch
Write-Output "Built $Destination"
