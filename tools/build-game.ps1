# Builds the game with its test tools (a development build) into Pit_Builds, the folder beside the project's.
# Usage: $env:UNITY_EDITOR = "C:\...\Unity.exe"; tools/build-game.ps1 [-OutputDir <folder>] [-Keep 5]
# The newest build is always Pit_Builds\Pit\Pit.exe. The one before it is renamed to "Pit <version>"; the last -Keep of
# those stay, older ones are deleted. The version is the project's (bundleVersion) and the build's number, one more than
# the highest there; version.txt in the build has it with the commit. A build that failed leaves the others as they were.
# The game's save is not in these folders, so every build goes on with the same one.
# The build needs the project closed in every editor, and the last build not running when it takes its place.
param(
    [string]$OutputDir = "",
    [ValidateRange(1, 1000)]
    [int]$Keep = 5
)

$ErrorActionPreference = "Stop"

$projectPath = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputDir)) { $OutputDir = Join-Path (Split-Path -Parent $projectPath) "Pit_Builds" }
$latestDir = Join-Path $OutputDir "Pit"
$versionName = "version.txt"
$resultsDir = Join-Path $projectPath "TestResults"
$logPath = Join-Path $resultsDir "game-build.log"
# What a build rewrites by itself: the shader prefiltering fields and the version.
$settings = @("ProjectSettings", "Assets/Settings")

if ([string]::IsNullOrWhiteSpace($env:UNITY_EDITOR) -or -not (Test-Path $env:UNITY_EDITOR)) {
    Write-Host "UNITY_EDITOR is not set to the Unity 6 editor executable, e.g. C:\Program Files\Unity\Hub\Editor\<version>\Editor\Unity.exe"
    exit 1
}

# The builds set aside, the oldest first.
function Get-OldBuilds {
    @(Get-ChildItem $OutputDir -Directory | Where-Object { $_.Name -match '^Pit \d+\.\d+\.\d+$' } | Sort-Object { Get-Number $_.Name })
}

function Get-Number([string]$version) { [int]($version -split '\.')[-1] }

function Get-ChangedSettings { @(git -C $projectPath -c core.quotepath=off diff --name-only -- $settings) }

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

$projectVersion = (Select-String -Path (Join-Path $projectPath "ProjectSettings/ProjectSettings.asset") -Pattern '^  bundleVersion: (\d+\.\d+)$').Matches[0].Groups[1].Value
$numbers = @(Get-OldBuilds | ForEach-Object { Get-Number $_.Name })
if ($latestVersion) { $numbers += Get-Number $latestVersion }
$number = 1 + [int]($numbers | Measure-Object -Maximum).Maximum
$version = "$projectVersion.$number"
$newDir = Join-Path $OutputDir "Pit $version"

$code = git -C $projectPath log -1 --format="%h %s"
$branch = git -C $projectPath rev-parse --abbrev-ref HEAD
if (git -C $projectPath status --porcelain -- Assets Packages ProjectSettings) { $code += " (with uncommitted changes)" }

$changedBefore = Get-ChangedSettings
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
# Not -Wait: that also waits for the licensing client the editor leaves running for other editors.
$editor = Start-Process -FilePath $env:UNITY_EDITOR -ArgumentList $editorArgs -NoNewWindow -PassThru
# Read now: PowerShell gives no exit code later without it.
$null = $editor.Handle
$editor.WaitForExit()

$rewritten = @(Get-ChangedSettings | Where-Object { $changedBefore -notcontains $_ })
if ($rewritten.Count -gt 0) {
    git -C $projectPath checkout --quiet -- $rewritten
    Write-Host "Put back the settings the build rewrote: $($rewritten -join ', ')"
}

if ($editor.ExitCode -ne 0 -or -not (Test-Path (Join-Path $newDir "Pit.exe"))) {
    if (Test-Path $newDir) { Remove-Item -Recurse -Force $newDir }
    Write-Host "The game was not built (the editor's exit code $($editor.ExitCode)). See $logPath"
    exit 1
}

Get-ChildItem $newDir -Directory -Filter "*_DoNotShip" | Remove-Item -Recurse -Force
[System.IO.File]::WriteAllLines((Join-Path $newDir $versionName), @($version, $code, $branch, (Get-Date -Format "yyyy-MM-dd HH:mm")))

try {
    if ($latestVersion) { Move-Build $latestDir (Join-Path $OutputDir "Pit $latestVersion") }
    Move-Build $newDir $latestDir
} catch {
    Write-Host "Built $newDir, but it could not become $latestDir ($($_.Exception.Message)). Is the game running? Close it and rename the folders by hand."
    exit 1
}

$old = Get-OldBuilds
if ($old.Count -gt $Keep) {
    $old[0..($old.Count - $Keep - 1)] | ForEach-Object {
        Write-Host "Deleted the old build $($_.Name)"
        Remove-Item -Recurse -Force $_.FullName
    }
}
Write-Host "Built $version`: $(Join-Path $latestDir "Pit.exe")"
exit 0
