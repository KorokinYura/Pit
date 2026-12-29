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
# A run with timed tests prints the foreign load while they measured (tools/foreign-load.ps1). Timed tests that broke a
# ceiling in a NOISY RUN run once more by themselves, with results in TestResults/<platform>-repeat.xml; those that break it
# in noise again are postponed, for a quiet PC.
# Exit codes: 0 green, 10 nothing red but postponed tests, any other red (Unity's own go up to 4).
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

. (Join-Path $PSScriptRoot "foreign-load.ps1")

$projectPath = Split-Path -Parent $PSScriptRoot
$resultsDir = Join-Path $projectPath "TestResults"
$resultsName = if ($Screenshots) { "screenshots" } else { $Platform.ToLowerInvariant() }
New-Item -ItemType Directory -Force $resultsDir | Out-Null

$editorArgs = @("-batchmode")
if ($Platform -eq "EditMode") {
    $editorArgs += "-nographics"
}
$saveDir = Join-Path $resultsDir "save"
$editorArgs += @(
    "-projectPath", "`"$projectPath`"",
    "-runTests", "-testPlatform", $Platform,
    "-pitSaveDir", "`"$saveDir`"",
    # Burst compiles every method before it first runs instead of in the background, so timed tests never measure
    # the managed fallback; the Performance tests ignore themselves without this flag.
    "--burst-force-sync-compilation"
)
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

# Starts Unity with a filter ("" for none) and prints what came of it. Returns the exit code, the timed tests and whether
# something is red that noise doesn't excuse.
function Invoke-Tests([string]$name, [string]$testFilter) {
    $resultsPath = Join-Path $resultsDir "$name.xml"
    $logPath = Join-Path $resultsDir "$name.log"
    if (Test-Path $resultsPath) { Remove-Item $resultsPath }
    if (Test-Path $logPath) { Remove-Item $logPath }
    # A new game every run; the game saves into this directory when play mode ends.
    if (Test-Path $saveDir) { Remove-Item -Recurse -Force $saveDir }
    New-Item -ItemType Directory -Force $saveDir | Out-Null

    $runArgs = $editorArgs + @("-testResults", "`"$resultsPath`"", "-logFile", "`"$logPath`"")
    if ($testFilter -ne "") {
        $runArgs += @("-testFilter", "`"$testFilter`"")
    }
    $sampler = Start-ForeignLoad
    try {
        # Not -Wait: that also waits for the licensing client the editor leaves running for other editors.
        $process = Start-Process -FilePath $env:UNITY_EDITOR -ArgumentList $runArgs -NoNewWindow -PassThru
        # Read now: PowerShell gives no exit code later without it.
        $null = $process.Handle
        $process.WaitForExit()
    } finally {
        $sampler.Stop()
    }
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
        return [pscustomobject]@{ ExitCode = $exitCode; IsRed = $true; Timed = $null }
    }

    [xml]$results = Get-Content $resultsPath
    $run = $results.'test-run'
    Write-Host "Passed: $($run.passed)  Failed: $($run.failed)  Skipped: $($run.skipped)  Inconclusive: $($run.inconclusive)  Total: $($run.total)"

    foreach ($case in $results.SelectNodes("//test-case[@result='Failed']")) {
        Write-Host "FAILED: $($case.fullname)"
        Write-Host "  $($case.failure.message.InnerText)"
    }

    # Unity's code for failed tests is no reason of its own.
    $isRed = $exitCode -ne 0 -and $exitCode -ne 2 -or [int]$run.inconclusive -gt 0
    if ([int]$run.total -eq 0) {
        Write-Host "No test ran: nothing matches the filter."
        $isRed = $true
    }
    # The smoke test skips itself when the save directory didn't reach the game; that must not pass silently.
    if ($Platform -eq "PlayMode" -and [int]$run.skipped -gt 0) {
        Write-Host "A PlayMode test was skipped; the smoke test skips only without -pitSaveDir."
        $isRed = $true
    }

    $timed = Get-TimedTests $results $sampler
    Write-ForeignLoad $timed $sampler (Join-Path $resultsDir "$name-load.csv")
    if ([int]$run.failed -gt $timed.NoisyFailed.Count) { $isRed = $true }
    if ($exitCode -eq 0 -and ($isRed -or [int]$run.failed -gt 0)) { $exitCode = 1 }
    [pscustomobject]@{ ExitCode = $exitCode; IsRed = $isRed; Timed = $timed }
}

# What an earlier run's repeat left would pass for this one's.
Remove-Item (Join-Path $resultsDir "$resultsName-repeat*") -ErrorAction SilentlyContinue
$first = Invoke-Tests $resultsName $Filter
$exitCode = $first.ExitCode
$noisy = if ($first.Timed) { @($first.Timed.NoisyFailed) } else { @() }
if ($noisy.Count -gt 0) {
    Write-Host "Ceilings broken in noise: $($noisy.Count) timed test(s). Once more, into $resultsName-repeat.xml:"
    $repeat = Invoke-Tests "$resultsName-repeat" ($first.Timed.FilterOf([string[]]@($noisy | ForEach-Object { $_.Name })))
    $postponed = if ($repeat.Timed) { @($repeat.Timed.NoisyFailed) } else { @() }
    if ($first.IsRed -or $repeat.IsRed -or $repeat.Timed.Count -lt $noisy.Count) {
        Write-Host "After the repeat: red."
    } elseif ($postponed.Count -gt 0) {
        $exitCode = 10
        Write-Host "After the repeat: nothing red but ceilings broken in noise again."
    } else {
        $exitCode = 0
        Write-Host "After the repeat: green."
    }
    if ($postponed.Count -gt 0) {
        Write-Host "POSTPONED: don't run these again now; tell Yura and measure them on a quiet PC:"
        $postponed | ForEach-Object { Write-Host "  $($_.Name)" }
    }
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
