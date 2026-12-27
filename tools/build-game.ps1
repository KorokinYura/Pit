# Builds the game with its test tools (a development build) into Pit_Builds, the folder beside the project's.
# Usage: $env:UNITY_EDITOR = "C:\...\Unity.exe"; tools/build-game.ps1 [-OutputDir <folder>] [-Keep 5]
# The newest build is always Pit_Builds\Pit\Pit.exe. The one before it is renamed to "Pit <version>"; the last -Keep of
# those stay, older ones are deleted. The version is the project's (bundleVersion) and the build's number, one more than
# the highest there; version.txt in the build has it with the commit. A build that failed leaves the others as they were.
# The game's save is not in these folders: all builds share one, and an older build may drop what a newer one saved.
# The build needs the project closed in every editor and no build of the game running.
param(
    [string]$OutputDir = "",
    [ValidateRange(1, 1000)]
    [int]$Keep = 5
)

$ErrorActionPreference = "Stop"

$projectPath = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputDir)) { $OutputDir = Join-Path (Split-Path -Parent $projectPath) "Pit_Builds" }
# A full path: .NET and Unity would read a relative one from folders of their own.
$OutputDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDir)
$latestDir = Join-Path $OutputDir "Pit"
$versionName = "version.txt"
$resultsDir = Join-Path $projectPath "TestResults"
$logPath = Join-Path $resultsDir "game-build.log"
# What a build rewrites by itself: the shader prefiltering fields and the version.
$settings = @("ProjectSettings", "Assets/Settings")
$settingsBackup = Join-Path $resultsDir "settings-before-build"

if ([string]::IsNullOrWhiteSpace($env:UNITY_EDITOR) -or -not (Test-Path $env:UNITY_EDITOR)) {
    Write-Host "UNITY_EDITOR is not set to the Unity 6 editor executable, e.g. C:\Program Files\Unity\Hub\Editor\<version>\Editor\Unity.exe"
    exit 1
}

# The builds set aside, the oldest first.
function Get-OldBuilds {
    @(Get-ChildItem $OutputDir -Directory | Where-Object { $_.Name -match '^Pit \d+\.\d+\.\d+$' } | Sort-Object { Get-Number $_.Name })
}

function Get-Number([string]$version) { [int]($version -split '\.')[-1] }

function Get-Changes { @(git -C $projectPath -c core.quotepath=off status --porcelain) }

# Copied, not checked out of git, so uncommitted edits stay.
function Backup-Settings {
    foreach ($folder in $settings) {
        $to = Join-Path $settingsBackup $folder
        New-Item -ItemType Directory -Force (Split-Path -Parent $to) | Out-Null
        Copy-Item -Recurse (Join-Path $projectPath $folder) $to
    }
}

# The backed up files the project's own differ from, by their paths in the project.
function Get-RewrittenSettings {
    foreach ($file in Get-ChildItem $settingsBackup -Recurse -File) {
        $path = $file.FullName.Substring($settingsBackup.Length + 1)
        $target = Join-Path $projectPath $path
        if (-not (Test-Path $target) -or (Get-FileHash $target).Hash -ne (Get-FileHash $file.FullName).Hash) { $path }
    }
}

# The backup goes last: one that is still there means a build that was cut off.
function Restore-Settings {
    foreach ($path in @(Get-RewrittenSettings)) {
        Copy-Item -Force (Join-Path $settingsBackup $path) (Join-Path $projectPath $path)
        Write-Host "Put back what the build rewrote: $path"
    }
    Remove-Item -Recurse -Force $settingsBackup
}

# A virus scanner may hold a new file for a moment.
function Move-Build([string]$from, [string]$to) {
    for ($try = 1; ; $try++) {
        try { [System.IO.Directory]::Move($from, $to); return }
        catch { if ($try -eq 5) { throw }; Start-Sleep -Seconds 2 }
    }
}

New-Item -ItemType Directory -Force $OutputDir, $resultsDir | Out-Null

$latestVersion = $null
if (Test-Path $latestDir) {
    $latestVersionPath = Join-Path $latestDir $versionName
    if (Test-Path $latestVersionPath) { $latestVersion = @(Get-Content $latestVersionPath)[0] }
    if ($latestVersion -notmatch '^\d+\.\d+\.\d+$') {
        Write-Host "$latestDir has no $versionName with its version: rename or delete that folder first."
        exit 1
    }
}

$insideOutput = $OutputDir.TrimEnd("\", "/") + [System.IO.Path]::DirectorySeparatorChar
$running = @(Get-Process | Where-Object { $_.Path -and $_.Path.StartsWith($insideOutput, [StringComparison]::OrdinalIgnoreCase) })
if ($running.Count -gt 0) {
    Write-Host "A build of the game is running ($($running[0].Path)): close it first."
    exit 1
}

if (Test-Path $settingsBackup) {
    $rewritten = @(Get-RewrittenSettings)
    if ($rewritten.Count -gt 0) {
        Write-Host "The last build was cut off and left its own settings in the project: $($rewritten -join ', ')."
        Write-Host "Copy them back from $settingsBackup, or delete that folder to keep them as they are."
        exit 1
    }
    Remove-Item -Recurse -Force $settingsBackup
}

$versionLine = Select-String -Path (Join-Path $projectPath "ProjectSettings/ProjectSettings.asset") -Pattern '^  bundleVersion: (\d+\.\d+)$'
if (-not $versionLine) {
    Write-Host "bundleVersion in ProjectSettings/ProjectSettings.asset is not two numbers, such as 0.1."
    exit 1
}
$projectVersion = $versionLine.Matches[0].Groups[1].Value
$numbers = @(Get-OldBuilds | ForEach-Object { Get-Number $_.Name })
if ($latestVersion) { $numbers += Get-Number $latestVersion }
$number = 1 + [int]($numbers | Measure-Object -Maximum).Maximum
$version = "$projectVersion.$number"
# Not yet named by its version: a build that was cut off must not count as one.
$newDir = Join-Path $OutputDir "Pit new"
if (Test-Path $newDir) { Remove-Item -Recurse -Force $newDir }

$code = git -C $projectPath log -1 --format="%h %s"
$branch = git -C $projectPath rev-parse --abbrev-ref HEAD
if (git -C $projectPath status --porcelain -- Assets Packages ProjectSettings) { $code += " (with uncommitted changes)" }

$changesBefore = Get-Changes
if (Test-Path $logPath) { Remove-Item $logPath }
$editorArgs = @(
    "-batchmode",
    "-projectPath", "`"$projectPath`"",
    "-buildTarget", "Win64",
    "-executeMethod", "Pit.Build.GameBuild.Run",
    "-pitBuildPlayer", "`"$(Join-Path $newDir "Pit.exe")`"",
    "-pitBuildVersion", $version,
    "-pitSaveDir", "`"$(Join-Path $resultsDir "save")`"",
    "-logFile", "`"$logPath`""
)
Write-Host "Building $version from $code"
$editor = $null
Backup-Settings
try {
    # Not -Wait: that also waits for the licensing client the editor leaves running for other editors.
    $editor = Start-Process -FilePath $env:UNITY_EDITOR -ArgumentList $editorArgs -NoNewWindow -PassThru
    # Read now: PowerShell gives no exit code later without it.
    $null = $editor.Handle
    # In short waits: PowerShell acts on Ctrl+C only between two calls.
    while (-not $editor.WaitForExit(500)) { }
} finally {
    # After Ctrl+C the editor may still be running.
    try { if ($editor -and -not $editor.HasExited) { $editor.Kill(); $editor.WaitForExit() } }
    catch { Write-Host "WARNING: the editor was not stopped: $($_.Exception.Message)" }
    Restore-Settings
}

$changes = @(Get-Changes | Where-Object { $changesBefore -notcontains $_ })
if ($changes.Count -gt 0) {
    Write-Host "WARNING: the project changed during the build. If the build did it, don't commit it:"
    $changes | ForEach-Object { Write-Host "  $_" }
}

if ($editor.ExitCode -ne 0 -or -not (Test-Path (Join-Path $newDir "Pit.exe"))) {
    if (Test-Path $newDir) { Remove-Item -Recurse -Force $newDir }
    Write-Host "The game was not built (the editor's exit code $($editor.ExitCode)). See $logPath"
    exit 1
}

Get-ChildItem $newDir -Directory -Filter "*_DoNotShip" | Remove-Item -Recurse -Force
[System.IO.File]::WriteAllLines((Join-Path $newDir $versionName), @($version, $code, $branch, (Get-Date -Format "yyyy-MM-dd HH:mm")))

$setAsideDir = Join-Path $OutputDir "Pit $latestVersion"
try {
    if ($latestVersion) { Move-Build $latestDir $setAsideDir }
    try { Move-Build $newDir $latestDir }
    catch {
        if ($latestVersion) { Move-Build $setAsideDir $latestDir }
        throw
    }
} catch {
    Write-Host "Built $version into $newDir, but it could not become $latestDir ($($_.Exception.Message)). The next run deletes it. The build before it is in $latestDir or $setAsideDir."
    exit 1
}
Write-Host "Built $version`: $(Join-Path $latestDir "Pit.exe")"

$old = @(Get-OldBuilds)
if ($old.Count -gt $Keep) {
    foreach ($build in $old[0..($old.Count - $Keep - 1)]) {
        try {
            Remove-Item -Recurse -Force $build.FullName
            Write-Host "Deleted the old build $($build.Name)"
        } catch {
            Write-Host "WARNING: the old build $($build.Name) was not deleted: $($_.Exception.Message)"
        }
    }
}
exit 0
