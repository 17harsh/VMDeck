#Requires -Version 5.1
param([switch]$NoSandbox)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'docs\VMDeck_Project_Overview.html'
$app = Join-Path $root 'src\VMDeck\bin\Release\VMDeck.exe'
$output = Join-Path $root 'VMDeck_Project_Overview.pdf'
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($app)
$html = [IO.File]::ReadAllText($source)
if (-not $html.Contains('data-product-version="' + $version.ProductVersion + '"') -or
    -not $html.Contains('data-file-version="' + $version.FileVersion + '"')) {
    throw 'Build Release and update the overview source to match its version before exporting.'
}
$browser = @(
    "$env:ProgramFiles\Google\Chrome\Application\chrome.exe",
    "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe"
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $browser) { throw 'Microsoft Edge or Google Chrome is required to export the overview.' }
$work = Join-Path $root ('artifacts\overview-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($work) | Out-Null
$candidate = Join-Path $work 'overview.pdf'
$arguments = @('--headless', '--disable-gpu', '--disable-background-networking', '--no-first-run',
    '--disable-software-rasterizer', '--no-default-browser-check', '--no-pdf-header-footer',
    ('--user-data-dir="' + (Join-Path $work 'browser') + '"'),
    ('--print-to-pdf="' + $candidate + '"'), ([Uri]$source).AbsoluteUri)
# Optional for restricted build environments; only this repository's local HTML is rendered.
if ($NoSandbox) { $arguments += '--no-sandbox' }
$process = Start-Process -FilePath $browser -ArgumentList $arguments -WindowStyle Hidden -PassThru
if (-not $process.WaitForExit(60000)) { throw 'PDF export took too long. The current PDF was preserved.' }
if ($process.ExitCode -ne 0 -or -not [IO.File]::Exists($candidate)) {
    throw 'Browser export failed. The current PDF was preserved.'
}
$bytes = [IO.File]::ReadAllBytes($candidate)
if ($bytes.Length -lt 10000 -or [Text.Encoding]::ASCII.GetString($bytes, 0, 5) -ne '%PDF-') {
    throw 'The candidate PDF is invalid. The current PDF was preserved.'
}
[IO.File]::Copy($candidate, $output, $true)
Write-Host "Exported overview: $output"
