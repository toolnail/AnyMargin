Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$script:Repo = Split-Path -Parent $PSScriptRoot

function Get-SourceFiles {
    # Build from either a checkout or an extracted release. Keep user data, local
    # work directories and generated binaries outside the source archive.
    $patterns = @(
        '.editorconfig','.gitattributes','.gitignore','LICENSE','*.md','Start AnyMargin.cmd',
        '.github/*.md','.github/ISSUE_TEMPLATE/*.yml','.github/workflows/*.yml',
        'assets/AnyMargin.ico','assets/AnyMargin.mp4','docs/*.md','docs/media/*.md','docs/media/*.gif','docs/media/*.png',
        'packaging/*.ps1','scripts/*.ps1','src/AnyMargin/*.cs','src/AnyMargin/Resources/*.json',
        'src/AnyMargin/app.manifest','src/AnyMargin/AnyMargin.exe.config','tests/*.cs'
    )
    foreach ($pattern in $patterns) {
        $directory = Join-Path $Repo ([IO.Path]::GetDirectoryName($pattern))
        $files = @(Get-ChildItem -File -Force -LiteralPath $directory -Filter ([IO.Path]::GetFileName($pattern)))
        if (!$files.Count) { throw "Missing source file matching $pattern" }
        foreach ($file in $files) {
            $file.FullName.Substring($Repo.Length + 1).Replace('\','/')
        }
    }
}

function Get-Roslyn {
    $locator = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
    if (-not (Test-Path -LiteralPath $locator)) {
        throw 'Install Visual Studio 2022 Build Tools with the .NET desktop build tools workload.'
    }
    $installation = & $locator -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath | Select-Object -First 1
    if (-not $installation) { throw 'Visual Studio MSBuild with Roslyn was not found.' }
    $compiler = Join-Path $installation 'MSBuild/Current/Bin/Roslyn/csc.exe'
    if (-not (Test-Path -LiteralPath $compiler)) { throw "Roslyn was not found at $compiler" }
    $compiler
}

function Get-FrameworkReferences {
    $reference = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies/Microsoft/Framework/.NETFramework/v4.8'
    $framework = if (Test-Path (Join-Path $reference 'PresentationFramework.dll')) {
        $reference
    } else {
        Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
    }
    $names = @('mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Runtime.Serialization','System.Xml','System.IO.Compression',
        'WindowsBase','PresentationCore','PresentationFramework','System.Xaml','UIAutomationClient','UIAutomationTypes')
    foreach ($name in $names) {
        $path = Join-Path $framework "$name.dll"
        if (-not (Test-Path $path)) { $path = Join-Path $framework "WPF/$name.dll" }
        if (-not (Test-Path $path)) { throw "Missing .NET Framework assembly $name" }
        '/reference:' + $path
    }
}

function Invoke-Compiler {
    param([string[]]$Arguments)
    $common = @('/nologo','/noconfig','/nostdlib+','/langversion:7.3','/deterministic+','/warnaserror+','/utf8output')
    $references = @(Get-FrameworkReferences)
    & (Get-Roslyn) @common @references @Arguments
    if ($LASTEXITCODE -ne 0) { throw "C# compilation failed (exit $LASTEXITCODE)." }
}
