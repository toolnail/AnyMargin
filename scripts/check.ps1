. "$PSScriptRoot/common.ps1"
Push-Location -LiteralPath $Repo
try {
    if (Test-Path -LiteralPath '.git') {
        $paths = @(git ls-files --cached --others --exclude-standard | Sort-Object -Unique)
        if ($LASTEXITCODE -ne 0) { throw 'Unable to enumerate Git project files.' }
    }
    else { $paths = @(Get-SourceFiles) }
    if ($paths.Count -eq 0) { throw 'No source files found.' }
    foreach ($file in $paths) {
        if ([IO.Path]::GetExtension($file) -notin @('.cs','.ps1','.json','.yml','.md','.config','.manifest','.cmd')) { continue }
        $text = Get-Content -LiteralPath $file -Raw -Encoding UTF8
        if (!$text.EndsWith("`n") -or $text -match '(?m)[ \t]+\r?$' -or $text -match '(?m)^[ ]*\t')
            { throw "Whitespace check failed: $file" }
        switch ([IO.Path]::GetExtension($file)) {
            '.ps1' {
                $tokens = $errors = $null
                $null = [Management.Automation.Language.Parser]::ParseInput($text, [ref]$tokens, [ref]$errors)
                if ($errors.Count -gt 0) { throw "PowerShell parse error in ${file}: $($errors[0].Message)" }
            }
            '.json' { $null = $text | ConvertFrom-Json }
        }
    }
    $resources = Join-Path $Repo 'src/AnyMargin/Resources'
    $en = (Get-Content "$resources/en.json" -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties.Name
    $zh = (Get-Content "$resources/zh-CN.json" -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties.Name
    if (Compare-Object ($en | Sort-Object) ($zh | Sort-Object)) { throw 'Localization resource keys differ.' }
}
finally { Pop-Location }
Write-Output 'PASS source whitespace, script syntax, and resource keys'
