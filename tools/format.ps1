# Formats Pit's C# code (Assets/_Pit, tools/analyzers and tools/foreign-load) with dotnet format by the rules in
# .editorconfig, or checks it.
# Usage: tools/format.ps1 [-Check]
# Without -Check it rewrites the files. With it nothing is written: it lists the files that would change and exits 1, or
# exits 0 when there are none. Naming violations are printed in both modes and never change the exit code: the formatter
# can't rename, so a person does. Needs a .NET SDK (tested with 11.0.101; .slnx files need at least
# 9.0.200) and the project files Unity wrote (Pit.slnx and its .csproj files); the editor may be open or closed.
# The first run restores the NuGet packages of the projects under tools/.
param(
    [switch]$Check
)

$ErrorActionPreference = "Stop"

$projectPath = Split-Path -Parent $PSScriptRoot
$solutionPath = Join-Path $projectPath "Pit.slnx"
$codeDir = "Assets/_Pit/"
$namingRule = "IDE1006"
$maxPasses = 5
$regenerate = "Agents: with the editor closed, any run of tools/run-editmode-tests.ps1 updates them (a small -Filter is enough); then run this again. If the editor is open or that did not help, ask Yura to regenerate the project files (Unity editor, Preferences > External Tools > Regenerate project files), or list the format check as pending in your report."

# The first dotnet run on a PC would otherwise print a banner and create an HTTPS development certificate.
$env:DOTNET_NOLOGO = "1"
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = "false"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
# MSBuild would leave idle worker processes behind for the next build, and Start-Process -Wait waits for those too.
$env:MSBUILDDISABLENODEREUSE = "1"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Host "dotnet is not installed: the formatter needs a .NET SDK, 9.0.200 or newer (tested with 11.0.101)."
    exit 1
}
if (-not (Test-Path $solutionPath)) {
    Write-Host "Pit.slnx is missing. $regenerate"
    exit 1
}

# Only the solution's projects: the repository root may hold stale .csproj files of deleted assemblies.
[xml]$solution = Get-Content $solutionPath
$projects = @($solution.SelectNodes("//Project") | ForEach-Object { $_.Path })
$compiled = @{}
foreach ($project in $projects) {
    $file = Join-Path $projectPath $project
    if (-not (Test-Path $file)) {
        Write-Host "$project is in Pit.slnx but missing on disk. $regenerate"
        exit 1
    }
    [xml]$content = Get-Content $file
    foreach ($item in $content.SelectNodes("//*[local-name()='Compile']")) {
        $compiled[$item.Include.Replace("\", "/")] = $true
    }
}

# dotnet format skips a file no project lists, so a stale project file would let the check pass over it.
$unlisted = @(Get-ChildItem (Join-Path $projectPath $codeDir) -Recurse -Filter *.cs |
    ForEach-Object { $_.FullName.Substring($projectPath.Length + 1).Replace("\", "/") } |
    Where-Object { -not $compiled.ContainsKey($_) })
if ($unlisted.Count -gt 0) {
    Write-Host "The project files are stale: these files are in none of the projects of Pit.slnx."
    $unlisted | ForEach-Object { Write-Host "  $_" }
    Write-Host $regenerate
    exit 1
}

# What to format: the solution Unity wrote, and the projects under tools/, which it doesn't list.
$targets = @([pscustomobject]@{ Name = "Pit"; Path = $solutionPath; Include = $codeDir })
$targets += @(Get-ChildItem (Join-Path $projectPath "tools/*/*/*.csproj") |
    ForEach-Object { [pscustomobject]@{ Name = $_.BaseName; Path = $_.FullName; Include = "tools/$($_.Directory.Parent.Name)/" } })

$reportDir = Join-Path $projectPath "TestResults/format"
if (Test-Path $reportDir) { Remove-Item -Recurse -Force $reportDir }
New-Item -ItemType Directory -Force $reportDir | Out-Null

# Runs one dotnet format command over one target and returns what its report lists: File, Line, Rule, Text.
function Invoke-Format($target, [string]$command, [string[]]$options) {
    $commandReport = Join-Path $reportDir "$($target.Name)-$command"
    $formatArgs = @("format", $command, "`"$($target.Path)`"", "--include", $target.Include, "--report", "`"$commandReport`"", "-v", "quiet") + $options
    if ($Check) { $formatArgs += "--verify-no-changes" }

    # Its messages go to a file: a file with wrong line endings prints a line for each of its lines.
    $errorPath = "$commandReport.log"
    $process = Start-Process -FilePath "dotnet" -ArgumentList $formatArgs -WorkingDirectory $projectPath -NoNewWindow -Wait -PassThru -RedirectStandardError $errorPath
    $reportPath = Join-Path $commandReport "format-report.json"
    # With --verify-no-changes it exits 2 when it found something; the report says what.
    $isExpected = $process.ExitCode -eq 0 -or ($Check -and $process.ExitCode -eq 2)
    if (-not $isExpected -or -not (Test-Path $reportPath)) {
        Write-Host "dotnet format $command of $($target.Name) failed (exit code $($process.ExitCode)):"
        Get-Content $errorPath | Select-Object -First 20 | ForEach-Object { Write-Host "  $_" }
        exit 1
    }

    foreach ($document in (Get-Content -Raw -Encoding UTF8 $reportPath | ConvertFrom-Json)) {
        foreach ($change in $document.FileChanges) {
            [pscustomobject]@{
                File = $document.FilePath.Substring($projectPath.Length + 1).Replace("\", "/")
                Line = $change.LineNumber
                Rule = $change.DiagnosticId
                Text = $change.FormatDescription
            }
        }
    }
}

# Both commands' findings in every target: the naming violations apart from what the formatter fixes itself.
function Get-Findings {
    $all = @($targets | ForEach-Object {
        Invoke-Format $_ "whitespace" @()
        Invoke-Format $_ "style" @("--severity", "warn")
    })
    [pscustomobject]@{
        Naming = @($all | Where-Object { $_.Rule -eq $namingRule } | Sort-Object File, Line, Text -Unique)
        Fixable = @($all | Where-Object { $_.Rule -ne $namingRule })
    }
}

$findings = Get-Findings
$flagged = $findings.Fixable
if (-not $Check) {
    # One pass can leave a fix undone (two of one rule in a file), so it repeats until a pass finds nothing.
    for ($pass = 1; $findings.Fixable.Count -gt 0 -and $pass -lt $maxPasses; $pass++) {
        $findings = Get-Findings
        $flagged += $findings.Fixable
    }
}

foreach ($finding in $findings.Naming) {
    Write-Host "NAMING: $($finding.File)($($finding.Line)): $($finding.Text)"
}

$files = @($flagged | Group-Object File | Sort-Object Name)
foreach ($file in $files) {
    $rules = ($file.Group | ForEach-Object { $_.Rule } | Sort-Object -Unique) -join ", "
    Write-Host "$($file.Name) ($rules)"
}

if ($Check) {
    Write-Host "Files to format: $($files.Count)  Naming violations: $($findings.Naming.Count)"
    if ($files.Count -gt 0) { exit 1 }
    exit 0
}

Write-Host "Files formatted: $($files.Count)  Naming violations: $($findings.Naming.Count)"
if ($findings.Fixable.Count -gt 0) {
    Write-Host "The last of $maxPasses passes still changed files; run it again, or fix these by hand:"
    $findings.Fixable | ForEach-Object { Write-Host "  $($_.File)($($_.Line)): $($_.Rule) $($_.Text)" }
    exit 1
}
exit 0
