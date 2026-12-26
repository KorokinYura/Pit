# Runs the EditMode (default) or PlayMode test suite in batchmode and prints the passed/failed counts.
# Usage: $env:UNITY_EDITOR = "C:\...\Unity.exe"; tools/run-editmode-tests.ps1 [-Platform EditMode|PlayMode] [-Filter <test name or regex>]
#        tools/run-editmode-tests.ps1 -Screenshots [-Filter <test name or regex>]
# Every run passes -pitSaveDir TestResults/save (emptied first), so nothing the editor runs can read or write the
# player's own save, and --burst-force-sync-compilation, which the timed Performance tests require. PlayMode renders
# (no -nographics), so a Unity window may show for a moment, plays the real scenes, and fails on a skipped test: its
# smoke test skips itself without -pitSaveDir.
# -Screenshots runs only the screenshot tour (ScreenshotTour, in PlayMode): it empties TestResults/screenshots first and
# lists the pictures written there. Every other PlayMode run leaves the tour out. A run in which no test ran fails.
# Every run prints the compiler and analyzer warnings of its compile; they never change the exit code, since a compile
# shows only the assemblies it rebuilt.
param(
    [ValidateSet("EditMode", "PlayMode")]
    [string]$Platform = "EditMode",
    [string]$Filter = "",
    [switch]$Screenshots
)

$ErrorActionPreference = "Stop"

if ($Screenshots) {
    if ($PSBoundParameters.ContainsKey("Platform") -and $Platform -ne "PlayMode") {
        Write-Error "-Screenshots runs in PlayMode; leave -Platform out."
        exit 1
    }
    $Platform = "PlayMode"
}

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
$resultsName = if ($Screenshots) { "screenshots" } else { $Platform.ToLowerInvariant() }
$resultsPath = Join-Path $resultsDir "$resultsName.xml"
$logPath = Join-Path $resultsDir "$resultsName.log"
New-Item -ItemType Directory -Force $resultsDir | Out-Null
if (Test-Path $resultsPath) { Remove-Item $resultsPath }
if (Test-Path $logPath) { Remove-Item $logPath }

$editorArgs = @("-batchmode")
if ($Platform -eq "EditMode") {
    $editorArgs += "-nographics"
}
# A new game every run; the game saves into this directory when play mode ends.
$saveDir = Join-Path $resultsDir "save"
if (Test-Path $saveDir) { Remove-Item -Recurse -Force $saveDir }
New-Item -ItemType Directory -Force $saveDir | Out-Null
$editorArgs += @(
    "-projectPath", "`"$projectPath`"",
    "-runTests", "-testPlatform", $Platform,
    "-testResults", "`"$resultsPath`"",
    "-logFile", "`"$logPath`"",
    "-pitSaveDir", "`"$saveDir`"",
    # Burst compiles every method before it first runs instead of in the background, so timed tests never measure
    # the managed fallback; the Performance tests ignore themselves without this flag.
    "--burst-force-sync-compilation"
)
if ($Filter -ne "") {
    $editorArgs += @("-testFilter", "`"$Filter`"")
}
$screenshotsDir = Join-Path $resultsDir "screenshots"
if ($Screenshots) {
    if (Test-Path $screenshotsDir) { Remove-Item -Recurse -Force $screenshotsDir }
    New-Item -ItemType Directory -Force $screenshotsDir | Out-Null
    # Naming the category also selects its [Explicit] tests.
    $editorArgs += @("-testCategory", "Screenshots")
} elseif ($Platform -eq "PlayMode") {
    # Left out, not skipped: a skipped test fails a PlayMode run (below), and a broad -Filter would run the tour.
    $editorArgs += @("-testCategory", "!Screenshots")
}

$process = Start-Process -FilePath $env:UNITY_EDITOR -ArgumentList $editorArgs -NoNewWindow -Wait -PassThru
$exitCode = $process.ExitCode

# Before the results: a run whose compile failed has none. The log repeats each warning.
if (Test-Path $logPath) {
    $warnings = @(Select-String -Path $logPath -Pattern "warning (CS|PIT|UNT|UAC|UAL|EA)\d+" |
        ForEach-Object { $_.Line.Trim() } | Sort-Object -Unique)
    $warnings | ForEach-Object { Write-Host $_ }
    Write-Host "Compiler and analyzer warnings: $($warnings.Count) (only in the assemblies this run rebuilt: 0 is no proof for the others)"
}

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
if ([int]$run.total -eq 0 -and $exitCode -eq 0) {
    Write-Host "No test ran: nothing matches the filter."
    $exitCode = 1
}
# The smoke test skips itself when the save directory didn't reach the game; that must not pass silently.
if ($Platform -eq "PlayMode" -and [int]$run.skipped -gt 0 -and $exitCode -eq 0) {
    Write-Host "A PlayMode test was skipped; the smoke test skips only without -pitSaveDir."
    $exitCode = 1
}

if ($Screenshots) {
    $pictures = @(Get-ChildItem $screenshotsDir -Filter *.png | Sort-Object Name)
    Write-Host "Screenshots: $($pictures.Count)"
    $pictures | ForEach-Object { Write-Host "  $($_.FullName)" }
    # The film's frames (FieldWind) are counted, not listed.
    $windFrames = @(Get-ChildItem (Join-Path $screenshotsDir "wind") -Filter *.png -ErrorAction SilentlyContinue)
    Write-Host "Wind frames: $($windFrames.Count) in $(Join-Path $screenshotsDir "wind")"
}

exit $exitCode
