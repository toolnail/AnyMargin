[CmdletBinding()]
param(
    [string]$OutputDirectory,
    [switch]$Release,
    [switch]$Installer,
    [string]$DistDirectory
)
. "$PSScriptRoot/common.ps1"
. "$PSScriptRoot/webview-sdk.ps1"
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $Repo 'work/build' }
$build = [System.IO.Path]::GetFullPath($OutputDirectory)
$null = New-Item -ItemType Directory -Path $build -Force
$source = Join-Path $Repo 'src/AnyMargin'
$exe = Join-Path $build 'AnyMargin.exe'
$webViewFiles = @(Get-WebViewSdk)
$webReferences = @($webViewFiles[0..1] | ForEach-Object { "/reference:$_" })
$files = @(Get-ChildItem -LiteralPath $source -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
$options = @('/target:winexe','/platform:x64','/optimize+', "/out:$exe", "/win32manifest:$source/app.manifest",
    "/win32icon:$Repo/assets/AnyMargin.ico", "/resource:$source/Resources/en.json,strings.en",
    "/resource:$source/Resources/zh-CN.json,strings.zh-CN")
Invoke-Compiler -Arguments ($options + $webReferences + $files)
Copy-Item -LiteralPath "$source/AnyMargin.exe.config" -Destination $build
Copy-Item -LiteralPath $webViewFiles -Destination $build
Write-Output "Built $exe"

if (-not ($Release -or $Installer)) { return }
if (-not $DistDirectory) { $DistDirectory = Join-Path $Repo 'work/dist' }
$dist = [System.IO.Path]::GetFullPath($DistDirectory)
$null = New-Item -ItemType Directory -Path $dist -Force
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion
$prefix = "AnyMargin-$version-win-x64"
$archive = Join-Path $dist "$prefix-portable.zip"

if ($Installer) {
    Copy-Item -LiteralPath @("$Repo/LICENSE","$Repo/THIRD-PARTY-NOTICES.md") -Destination $build
    & "$Repo/packaging/build-msi.ps1" -BuildDirectory $build -Destination (Join-Path $dist "$prefix-setup.msi") -Version $version
}

$webPayload = @($WebViewBinaryNames | ForEach-Object { Join-Path $build $_ })
Compress-Archive -LiteralPath (@($exe, "$exe.config", "$Repo/LICENSE", "$Repo/THIRD-PARTY-NOTICES.md",
    "$Repo/README.md", "$Repo/README.zh-CN.md", "$Repo/docs", "$Repo/SECURITY.md",
    "$Repo/CONTRIBUTING.md", "$Repo/ROADMAP.md", "$Repo/RELEASE-NOTES.md") + $webPayload) -DestinationPath $archive -Force
Add-Type -AssemblyName System.IO.Compression.FileSystem
$sourceArchive = Join-Path $dist "AnyMargin-$version-source.zip"
$stream = [IO.File]::Create($sourceArchive)
try {
    $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($name in (Get-SourceFiles | Sort-Object -Unique)) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $Repo $name), $name)
        }
    }
    finally { $zip.Dispose() }
}
finally { $stream.Dispose() }
$demo = Join-Path $dist 'AnyMargin.mp4'
Copy-Item -LiteralPath "$Repo/assets/AnyMargin.mp4" -Destination $demo -Force
$artifacts = @($archive, $sourceArchive, $demo)
if ($Installer) { $artifacts += Join-Path $dist "$prefix-setup.msi" }
Get-FileHash -Algorithm SHA256 -LiteralPath $artifacts |
    ForEach-Object { "$($_.Hash.ToLowerInvariant())  $(Split-Path -Leaf $_.Path)" } |
    Set-Content -Encoding ascii -LiteralPath (Join-Path $dist 'SHA256SUMS.txt')
