# The evergreen browser runtime is serviced separately by Windows.
$script:WebViewSdkVersion = '1.0.2903.40'
$script:WebViewBinaryNames = @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll','WebView2Loader.dll')

function Test-WebViewSdk([string[]]$Files) {
    if ($Files.Count -ne $WebViewBinaryNames.Count) { return $false }
    foreach ($file in $Files) {
        if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { return $false }
        if ([Diagnostics.FileVersionInfo]::GetVersionInfo($file).FileVersion -ne $WebViewSdkVersion) { return $false }
    }
    return $true
}

function Get-WebViewSdk {
    $installation = Split-Path -Parent (Get-Roslyn)
    for ($level = 0; $level -lt 4; $level++) { $installation = Split-Path -Parent $installation }
    $local = Join-Path $installation 'Common7/IDE/PrivateAssemblies'
    $files = @($WebViewBinaryNames | ForEach-Object { Join-Path $local $_ })
    if (Test-WebViewSdk $files) { return $files }

    $root = Join-Path $Repo "work/sdk/WebView2-$WebViewSdkVersion"
    $core = 'Microsoft.Web.WebView2.Core.dll'
    $wpf = 'Microsoft.Web.WebView2.Wpf.dll'
    $files = @((Join-Path $root "lib/net462/$core"), (Join-Path $root "lib/net462/$wpf"),
        (Join-Path $root 'runtimes/win-x64/native/WebView2Loader.dll'))
    if (Test-WebViewSdk $files) { return $files }

    $stage = Join-Path $Repo ('work/sdk/download-' + [guid]::NewGuid().ToString('N'))
    $null = New-Item -ItemType Directory -Path $stage -Force
    $archive = Join-Path $stage 'webview2.zip'
    $uri = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$WebViewSdkVersion/microsoft.web.webview2.$WebViewSdkVersion.nupkg"
    Invoke-WebRequest -Uri $uri -UseBasicParsing -OutFile $archive
    Expand-Archive -LiteralPath $archive -DestinationPath $root -Force
    if (-not (Test-WebViewSdk $files)) {
        throw "Version $WebViewSdkVersion of the Microsoft WebView2 SDK is incomplete."
    }
    return $files
}
