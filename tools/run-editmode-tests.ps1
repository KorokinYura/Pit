# Runs the EditMode test suite in batchmode and prints the passed/failed counts.
# Usage: $env:UNITY_EDITOR = "C:\...\Unity.exe"; tools/run-editmode-tests.ps1 [-Filter <test name or regex>]
param(
    [string]$Filter = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($env:UNITY_EDITOR)) {
    Write-Error "UNITY_EDITOR is not set. Set it to the Unity 6 editor executable, e.g. C:\Program Files\Unity\Hub\Editor\<version>\Editor\Unity.exe"
    exit 1
}
if (-not (Test-Path $env:UNITY_EDITOR)) {
    Write-Error "UNITY_EDITOR points to a missing file: $env:UNITY_EDITOR"
    exit 1
}

$projectPath = Split-Path -Parent $PSScriptRoot
$resultsDir = Join-Path $projectPath "TestResults"
$resultsPath = Join-Path $resultsDir "editmode.xml"
$logPath = Join-Path $resultsDir "editmode.log"
New-Item -ItemType Directory -Force $resultsDir | Out-Null
if (Test-Path $resultsPath) { Remove-Item $resultsPath }

$editorArgs = @(
    "-batchmode", "-nographics",
    "-projectPath", "`"$projectPath`"",
    "-runTests", "-testPlatform", "EditMode",
    "-testResults", "`"$resultsPath`"",
    "-logFile", "`"$logPath`""
)
if ($Filter -ne "") {
    $editorArgs += @("-testFilter", "`"$Filter`"")
}

$process = Start-Process -FilePath $env:UNITY_EDITOR -ArgumentList $editorArgs -NoNewWindow -Wait -PassThru
$exitCode = $process.ExitCode

if (-not (Test-Path $resultsPath)) {
    Write-Host "No test results produced (exit code $exitCode). See $logPath"
    if ($exitCode -eq 0) { $exitCode = 1 }
    exit $exitCode
}

[xml]$results = Get-Content $resultsPath
$run = $results.'test-run'
Write-Host "Passed: $($run.passed)  Failed: $($run.failed)  Skipped: $($run.skipped)  Inconclusive: $($run.inconclusive)  Total: $($run.total)"

foreach ($case in $results.SelectNodes("//test-case[@result='Failed']")) {
    Write-Host "FAILED: $($case.fullname)"
    Write-Host "  $($case.failure.message.InnerText)"
}

if (([int]$run.failed -gt 0 -or [int]$run.inconclusive -gt 0) -and $exitCode -eq 0) {
    $exitCode = 1
}

exit $exitCode
