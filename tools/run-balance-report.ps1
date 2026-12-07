# Runs the headless balance report (Pit.Tests.Reports.BalanceReport, explicit, category Balance) in batchmode and prints
# the path of the Markdown report it writes to BalanceReports/.
# Usage: $env:UNITY_EDITOR = "C:\...\Unity.exe"; tools/run-balance-report.ps1
# Like tools/run-editmode-tests.ps1 it passes -pitSaveDir TestResults/save (emptied first), so nothing the editor runs can
# read or write the player's own save, and --burst-force-sync-compilation, so the measured tick time is Burst code.
# It also passes -pitBalanceReport, which only this script passes: the report ignores itself without it, so a broad
# -Filter given to tools/run-editmode-tests.ps1 never starts it.
# Close the project in the editor first. It plays every scenario x seed for game hours, so it takes a while.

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
$resultsPath = Join-Path $resultsDir "balance.xml"
$logPath = Join-Path $resultsDir "balance.log"
$reportDir = Join-Path $projectPath "BalanceReports"
New-Item -ItemType Directory -Force $resultsDir | Out-Null
if (Test-Path $resultsPath) { Remove-Item $resultsPath }

$saveDir = Join-Path $resultsDir "save"
if (Test-Path $saveDir) { Remove-Item -Recurse -Force $saveDir }
New-Item -ItemType Directory -Force $saveDir | Out-Null

$started = Get-Date
$editorArgs = @(
    "-batchmode", "-nographics",
    "-projectPath", "`"$projectPath`"",
    "-runTests", "-testPlatform", "EditMode",
    "-testFilter", "Pit.Tests.Reports.BalanceReport",
    "-testCategory", "Balance",
    "-testResults", "`"$resultsPath`"",
    "-logFile", "`"$logPath`"",
    "-pitSaveDir", "`"$saveDir`"",
    "--burst-force-sync-compilation",
    "-pitBalanceReport"
)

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

$report = $null
if (Test-Path $reportDir) {
    $report = Get-ChildItem $reportDir -Filter "balance-*.md" | Where-Object { $_.LastWriteTime -ge $started } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
}
if ($null -eq $report) {
    Write-Host "No balance report was written. See $logPath"
    if ($exitCode -eq 0) { $exitCode = 1 }
    exit $exitCode
}

Write-Host "Balance report: $($report.FullName)"
# A skipped or inconclusive result means part of the report did not run as asked; that must not pass silently.
if (([int]$run.failed -gt 0 -or [int]$run.inconclusive -gt 0 -or [int]$run.skipped -gt 0) -and $exitCode -eq 0) {
    Write-Host "The report run did not pass cleanly (failed, skipped or inconclusive)."
    $exitCode = 1
}

exit $exitCode
