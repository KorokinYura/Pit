# Builds the rendered speed tests into a Windows player (a development build), runs it and prints what they measured.
# Usage: $env:UNITY_EDITOR = "C:\...\Unity.exe"
#        tools/run-player-speed.ps1 -Filter <test name or regex> [-Width 1920] [-Height 1080] [-SkipBuild] [-TimeLimitSeconds 1200]
# The player lies in Builds/Speed. Its window has one size, so only the fixtures of that size run (the size is in their
# names: WallDenseFieldTests(1920,1080)); a second size is a second run. The filter is fixed when the player is built, so
# -SkipBuild, which starts the last build again, takes only the filter and the size of that build.
# The player gets -pitSaveDir TestResults/player-save (emptied first), so it never reads or writes the game's own save, and
# writes TestResults/player.xml and player.log. The run fails when a test failed or was skipped, when none ran, when the
# player ends without results and when it runs longer than the time limit.
# It prints the foreign load while the tests measured (tools/foreign-load.ps1). A NOISY RUN is made once more, whole, since
# its numbers are its purpose; the second run's results are in player-repeat.xml. Noisy again, it is postponed: exit code
# 10, or 1 when a test failed for more than a ceiling broken in noise.
# The build needs the project closed in every editor. It may rewrite shader and project settings: the script names the
# changed files, which are not for a commit. Don't cover or minimize the window during a timed run.
param(
    [Parameter(Mandatory)]
    [string]$Filter,
    [int]$Width = 1920,
    [int]$Height = 1080,
    [switch]$SkipBuild,
    [int]$TimeLimitSeconds = 1200
)

$ErrorActionPreference = "Stop"

. (Join-Path $PSScriptRoot "foreign-load.ps1")

$projectPath = Split-Path -Parent $PSScriptRoot
$buildDir = Join-Path $projectPath "Builds\Speed"
$playerPath = Join-Path $buildDir "PlayerWithTests.exe"
# The filter the player was built with, and the code (Get-Code); written once the build succeeded.
$builtFilterPath = Join-Path $buildDir "filter.txt"
$builtCodePath = Join-Path $buildDir "code.txt"
$resultsDir = Join-Path $projectPath "TestResults"
$buildLogPath = Join-Path $resultsDir "player-build.log"
$saveDir = Join-Path $resultsDir "player-save"

if ($Filter -match '[;"!]') {
    Write-Host "-Filter is one regex here: no ';', '!' or quotes."
    exit 1
}
$sizedFilter = "^(?=.*(?:$Filter)).*\($Width,$Height\)"

# The last commit, and whether files that go into a player differ from it.
function Get-Code {
    $commit = git -C $projectPath rev-parse --short HEAD
    $changed = @(git -C $projectPath status --porcelain -- Assets Packages ProjectSettings)
    if ($changed.Count -gt 0) { "$commit with uncommitted changes" } else { "$commit" }
}

New-Item -ItemType Directory -Force $resultsDir | Out-Null

# Before a build, which changes settings by itself.
$code = Get-Code
$builtCode = $code
if ($SkipBuild) {
    if (-not (Test-Path $playerPath) -or -not (Test-Path $builtFilterPath) -or -not (Test-Path $builtCodePath)) {
        Write-Host "There is no finished build in $buildDir`: run without -SkipBuild."
        exit 1
    }
    $builtFilter = (Get-Content $builtFilterPath -Raw).Trim()
    if ($builtFilter -cne $sizedFilter) {
        Write-Host "The player was built for another filter or size: run without -SkipBuild."
        Write-Host "  built:  $builtFilter"
        Write-Host "  wanted: $sizedFilter"
        exit 1
    }
    $builtCode = (Get-Content $builtCodePath -Raw).Trim()
} else {
    if ([string]::IsNullOrWhiteSpace($env:UNITY_EDITOR) -or -not (Test-Path $env:UNITY_EDITOR)) {
        Write-Host "UNITY_EDITOR is not set to the Unity 6 editor executable, e.g. C:\Program Files\Unity\Hub\Editor\<version>\Editor\Unity.exe"
        exit 1
    }
    if (Test-Path $buildDir) { Remove-Item -Recurse -Force $buildDir }
    New-Item -ItemType Directory -Force $buildDir | Out-Null
    if (Test-Path $buildLogPath) { Remove-Item $buildLogPath }
    # A save directory for the editor too, as every run of a script has.
    $editorSaveDir = Join-Path $resultsDir "save"
    $editorArgs = @(
        "-batchmode",
        "-projectPath", "`"$projectPath`"",
        "-runTests", "-testPlatform", "StandaloneWindows64",
        "-testFilter", "`"$sizedFilter`"",
        "-pitSpeedPlayer", "`"$buildDir`"",
        # Leaves the sender of results to an editor out of the player: the player writes them to a file.
        "-doNotReportTestResultsBackToEditor",
        "-pitSaveDir", "`"$editorSaveDir`"",
        "-logFile", "`"$buildLogPath`""
    )
    # Not -Wait: that also waits for the licensing client the editor leaves running for other editors.
    $editor = Start-Process -FilePath $env:UNITY_EDITOR -ArgumentList $editorArgs -NoNewWindow -PassThru
    # Read now: PowerShell gives no exit code later without it.
    $null = $editor.Handle
    $editor.WaitForExit()
    if (Test-Path $buildLogPath) {
        $warnings = @(Select-String -Path $buildLogPath -Pattern "warning (CS|PIT|UNT|UAC|UAL|EA)\d+" |
            ForEach-Object { $_.Line.Trim() } | Sort-Object -Unique)
        $warnings | ForEach-Object { Write-Host $_ }
    }

    $changed = @(git -C $projectPath status --porcelain -- ProjectSettings "Assets/*.asset" Packages)
    if ($changed.Count -gt 0) {
        Write-Host "WARNING: settings or assets differ from the last commit. A build rewrites the shader prefiltering fields; put those back with git checkout, never commit them:"
        $changed | ForEach-Object { Write-Host "  $_" }
    }

    # The editor's exit code says nothing here: with no player started it reports a run without results.
    $isBuilt = (Test-Path $buildLogPath) -and (Select-String -Path $buildLogPath -Pattern "Build Finished, Result: Success" -Quiet)
    if (-not $isBuilt -or -not (Test-Path $playerPath)) {
        Write-Host "The player was not built (the editor's exit code $($editor.ExitCode)). See $buildLogPath"
        exit 1
    }
    [System.IO.File]::WriteAllText($builtFilterPath, $sizedFilter)
    [System.IO.File]::WriteAllText($builtCodePath, $builtCode)
    Write-Host "Built $playerPath"
}

# Runs the built player and prints what it measured. Returns whether a test is red that noise doesn't excuse, and whether
# one was noisy.
function Invoke-Player([string]$name) {
    $resultsPath = Join-Path $resultsDir "$name.xml"
    $logPath = Join-Path $resultsDir "$name.log"
    if (Test-Path $resultsPath) { Remove-Item $resultsPath }
    if (Test-Path $logPath) { Remove-Item $logPath }
    if (Test-Path $saveDir) { Remove-Item -Recurse -Force $saveDir }
    New-Item -ItemType Directory -Force $saveDir | Out-Null
    # The game starts in full screen by default and would leave the window's size: 1 is WindowMode.Windowed.
    [System.IO.File]::WriteAllText((Join-Path $saveDir "settings.json"), '{ "Window": 1 }')

    $playerArgs = @(
        "-pitSaveDir", "`"$saveDir`"",
        "-pitResults", "`"$resultsPath`"",
        "-logFile", "`"$logPath`"",
        "-screen-width", $Width, "-screen-height", $Height, "-screen-fullscreen", "0",
        # Without a frame, so a window as large as the screen is not cut.
        "-popupwindow"
    )
    $sampler = Start-ForeignLoad
    try {
        $player = Start-Process -FilePath $playerPath -ArgumentList $playerArgs -PassThru
        $null = $player.Handle
        # It inherits the caller's priority, and a low one slows a timed run on a busy PC.
        try {
            $player.PriorityClass = "Normal"
            $player.Refresh()
            $priority = $player.PriorityClass
        } catch {
            $priority = "unknown ($($_.Exception.Message))"
        }
        $isEnded = $player.WaitForExit($TimeLimitSeconds * 1000)
        if (-not $isEnded) {
            $player.Kill()
            $player.WaitForExit()
        }
    } finally {
        $sampler.Stop()
    }
    if (-not $isEnded) {
        Write-Host "The player ran longer than $TimeLimitSeconds s and was stopped. See $logPath"
        return [pscustomobject]@{ IsRed = $true; IsNoisy = $false }
    }

    if (-not (Test-Path $resultsPath)) {
        Write-Host "The player ended without results (exit code $($player.ExitCode)). See $logPath"
        return [pscustomobject]@{ IsRed = $true; IsNoisy = $false }
    }

    [xml]$results = Get-Content $resultsPath -Encoding UTF8
    $run = $results.'test-run'
    $environment = $run.environment
    Write-Host "Player: $($environment.'graphics-api'), $($environment.'threading-mode'), $($environment.'scripting-backend'), development build, window $($environment.window), priority $priority, built from $builtCode"
    if ($SkipBuild -and ($builtCode -cne $code -or $code -match "uncommitted")) {
        Write-Host "WARNING: the player may be of other code than this folder's, which is at $code. Run without -SkipBuild to measure that."
    }
    $lines = @($results.SelectNodes("//test-case/output") | ForEach-Object { $_.InnerText -split "`r?`n" } | Where-Object { $_.StartsWith("[Perf]") })
    $lines | ForEach-Object { Write-Host $_ }
    if ($lines -match "HELD BACK") {
        Write-Host "WARNING: something held the frames back though the player turns vertical sync off. Likely the graphics driver forces it on (NVIDIA Control Panel, Vertical sync; a profile that turns it off holds for one path of the exe), or a frame limiter runs. The frame times above are the screen's; of this run only the times of the main thread, the render thread and the drawing on worker threads are the game's. The graphics card's time reads high in such a run."
    }
    if ($lines -match "TOO FEW FRAMES TIMED") {
        Write-Host "WARNING: a set has timings for too few of its frames: its thread and graphics card times say little, nor whether the screen held the frames back."
    }
    if ($lines -match "unfocused in [1-9]") {
        Write-Host "WARNING: the window was not focused in some of the frames. Check that nothing covered or minimized it: such a window may not be drawn as in play."
    }
    Write-Host "Passed: $($run.passed)  Failed: $($run.failed)  Skipped: $($run.skipped)  Inconclusive: $($run.inconclusive)  Total: $($run.total)"
    foreach ($case in $results.SelectNodes("//test-case[@result='Failed' or @result='Skipped']")) {
        Write-Host "$($case.result.ToUpperInvariant()): $($case.fullname)"
        Write-Host "  $($case.SelectSingleNode('failure/message|reason/message').InnerText)"
    }

    if ([int]$run.total -eq 0) {
        Write-Host "No test ran: no fixture of ${Width}x$Height matches the filter."
    }
    $timed = Get-TimedTests $results $sampler
    Write-ForeignLoad $timed $sampler (Join-Path $resultsDir "$name-load.csv")
    $isRed = [int]$run.total -eq 0 -or [int]$run.total - [int]$run.passed -gt $timed.NoisyFailed.Count
    [pscustomobject]@{ IsRed = $isRed; IsNoisy = $timed.Noisy.Count -gt 0 }
}

# What an earlier run's repeat left would pass for this one's.
Remove-Item (Join-Path $resultsDir "player-repeat*") -ErrorAction SilentlyContinue
$run = Invoke-Player "player"
$isRed = $run.IsRed
if ($run.IsNoisy) {
    Write-Host "Once more, because of the noise, into player-repeat.xml:"
    $run = Invoke-Player "player-repeat"
    $isRed = $isRed -or $run.IsRed
    if ($run.IsNoisy) {
        Write-Host "POSTPONED: noisy again. Don't run it again now; tell Yura and measure it on a quiet PC."
    }
}
if ($isRed) { exit 1 }
if ($run.IsNoisy) { exit 10 }
exit 0
