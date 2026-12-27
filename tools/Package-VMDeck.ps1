#Requires -Version 5.1
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $root 'VMDeck.sln'
$app = Join-Path $root 'src\VMDeck\bin\Release\VMDeck.exe'
$tests = Join-Path $root 'tests\VMDeck.Tests\bin\Release\VMDeck.Tests.exe'
$guide = Join-Path $PSScriptRoot 'Setup.txt'
$dist = Join-Path $root 'dist'
$release = Join-Path $dist 'VMDeck.zip'

$msbuild = Get-Command MSBuild.exe -CommandType Application -ErrorAction SilentlyContinue
if (-not $msbuild) {
    $pattern = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\2022\*\MSBuild\Current\Bin\MSBuild.exe'
    $msbuild = (Get-Item -Path $pattern -ErrorAction SilentlyContinue | Select-Object -First 1).FullName
}
if (-not $msbuild) {
    throw 'Install Visual Studio 2022 Build Tools with MSBuild and the .NET Framework 4.8 targeting pack.'
}

& $msbuild $solution /nologo /v:minimal /p:Configuration=Release
if ($LASTEXITCODE -ne 0) { throw "Release build failed with exit code $LASTEXITCODE." }

& $tests
if ($LASTEXITCODE -ne 0) { throw "Tests failed with exit code $LASTEXITCODE." }

# Only these files belong in the public ZIP. Verify the candidate before replacing the release.
$files = @($app, $guide)
[IO.Directory]::CreateDirectory($dist) | Out-Null
$work = Join-Path $dist ([Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($work) | Out-Null
$candidate = Join-Path $work 'VMDeck.zip'
$check = Join-Path $work 'check'
try {
    Compress-Archive -LiteralPath $files -DestinationPath $candidate -CompressionLevel Optimal
    Expand-Archive -LiteralPath $candidate -DestinationPath $check

    foreach ($source in $files) {
        $copy = Join-Path $check (Split-Path -Leaf $source)
        if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $copy).Hash) {
            throw "Archive verification failed for $copy."
        }
    }

    if ([IO.File]::Exists($release)) {
        $backup = Join-Path $work 'previous.zip'
        [IO.File]::Replace($candidate, $release, $backup)
        [IO.File]::Delete($backup)
    } else {
        [IO.File]::Move($candidate, $release)
    }
    Write-Host "Verified package: $release"
} finally {
    foreach ($source in $files) {
        [IO.File]::Delete((Join-Path $check (Split-Path -Leaf $source)))
    }
    [IO.File]::Delete($candidate)
    if ([IO.Directory]::Exists($check)) { [IO.Directory]::Delete($check) }
    [IO.Directory]::Delete($work)
}
