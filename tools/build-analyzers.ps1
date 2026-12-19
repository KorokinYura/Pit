# Builds Pit's own Roslyn analyzers (tools/analyzers), runs their tests and, only when all pass, copies the DLL to
# Assets/_Pit/Analyzers/, where Unity's script compile loads it. Run it after every change under tools/analyzers and commit
# the DLL with its source.
# Usage: tools/build-analyzers.ps1
# The same source gives the same file with the same .NET SDK, so "unchanged" means that the committed DLL matches its
# source. Needs a .NET SDK (tested with 11.0.101) and the .NET 10 runtime for the tests; the first run restores the pinned
# NuGet packages. Exits 1 when the build or a test fails, and then copies nothing. Unity is not needed; an open editor
# recompiles every assembly once the DLL changed.

$ErrorActionPreference = "Stop"

$projectPath = Split-Path -Parent $PSScriptRoot
$sourceDir = Join-Path $projectPath "tools/analyzers"
$testProject = Join-Path $sourceDir "Pit.Analyzers.Tests/Pit.Analyzers.Tests.csproj"
$builtPath = Join-Path $sourceDir "Pit.Analyzers/bin/Release/netstandard2.0/Pit.Analyzers.dll"
$installedPath = Join-Path $projectPath "Assets/_Pit/Analyzers/Pit.Analyzers.dll"

# As in tools/format.ps1: no banner, no certificate, no idle MSBuild processes left behind.
$env:DOTNET_NOLOGO = "1"
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = "false"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:MSBUILDDISABLENODEREUSE = "1"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Host "dotnet is not installed: the analyzers need a .NET SDK (tested with 11.0.101)."
    exit 1
}

# An old DLL must not pass for this build's.
if (Test-Path $builtPath) { Remove-Item $builtPath }

# The tests reference the analyzers, so this builds both. A run that finds no test fails: it would prove nothing.
& dotnet test $testProject --configuration Release "--" RunConfiguration.TreatNoTestsAsError=true
if ($LASTEXITCODE -ne 0) {
    Write-Host "The build or a test failed: Pit.Analyzers.dll was not copied."
    exit 1
}
if (-not (Test-Path $builtPath)) {
    Write-Host "The build left no $builtPath."
    exit 1
}

$hash = (Get-FileHash $builtPath).Hash
if ((Test-Path $installedPath) -and (Get-FileHash $installedPath).Hash -eq $hash) {
    Write-Host "Pit.Analyzers.dll is unchanged (SHA-256 $hash)."
    exit 0
}

Copy-Item $builtPath $installedPath
Write-Host "Pit.Analyzers.dll copied to Assets/_Pit/Analyzers (SHA-256 $hash)."
exit 0
