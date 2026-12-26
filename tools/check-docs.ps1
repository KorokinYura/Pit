# Checks the size and the links of the documents: docs/, CLAUDE.md and .claude/agents/. GitHub runs it on every pull
# request (.github/workflows/docs.yml).
# Usage: tools/check-docs.ps1 [-Update]
# The limits: 25 KB a file and 600 characters a line outside tables and code blocks. Every relative link, its #heading
# and every docs/... path to a .md file has to exist.
# tools/check-docs-exceptions.txt lists the files that are over a limit: the path, the bytes and the number of long lines
# each may have. An entry only goes down: a file that shrank by more than 1 KB, lost a long line or is gone fails the check
# until -Update has lowered or removed its entry. -Update never raises or adds one; that is done by hand, with Yura's yes.
param(
    [switch]$Update
)

$ErrorActionPreference = "Stop"

$maxBytes = 25KB
$maxLine = 600
$slack = 1KB
$projectPath = Split-Path -Parent $PSScriptRoot
$exceptionsPath = Join-Path $PSScriptRoot "check-docs-exceptions.txt"
$utf8 = New-Object System.Text.UTF8Encoding $false

function Get-Prose([string]$text) {
    # The lines with their numbers, without the code blocks.
    $fence = ""
    $number = 0
    foreach ($line in $text.Split("`n")) {
        $number++
        if ($fence) {
            if ($line -match '^\s*(`{3,}|~{3,})\s*$' -and $Matches[1].StartsWith($fence)) { $fence = "" }
            continue
        }
        if ($line -match '^\s*(?:(?:[-*+]|\d+\.)\s+)?(`{3,}(?=[^`]*$)|~{3,})') { $fence = $Matches[1]; continue }
        [pscustomobject]@{ Number = $number; Text = $line }
    }
}

function Get-Anchors([string]$path) {
    # The #names GitHub gives the headings of a file; a repeated one gets -1, -2 and so on.
    $seen = @{}
    foreach ($line in Get-Prose $texts[$path]) {
        if ($line.Text -notmatch '^#{1,6}\s+(.+?)\s*$') { continue }
        $title = $Matches[1] -replace '\[([^\]]*)\]\([^)]*\)', '$1'
        $slug = ($title.ToLowerInvariant() -replace '[^\p{L}\p{N}_\- ]', '') -replace ' ', '-'
        if ($seen.ContainsKey($slug)) { $seen[$slug]++; "$slug-$($seen[$slug])" } else { $seen[$slug] = 0; $slug }
    }
}

$files = @(Get-ChildItem (Join-Path $projectPath "docs") -Recurse -Filter *.md) +
    @(Get-ChildItem (Join-Path (Join-Path $projectPath ".claude") "agents") -Filter *.md) +
    @(Get-Item (Join-Path $projectPath "CLAUDE.md"))
$texts = @{}
foreach ($file in $files) {
    $path = $file.FullName.Substring($projectPath.Length + 1).Replace("\", "/")
    $texts[$path] = [IO.File]::ReadAllText($file.FullName, $utf8).Replace("`r", "")
}
[string[]]$paths = @($texts.Keys)
[Array]::Sort($paths, [StringComparer]::Ordinal)

$exceptions = @{}
$header = New-Object System.Collections.Generic.List[string]
foreach ($line in [IO.File]::ReadAllLines($exceptionsPath, $utf8)) {
    if ($line.StartsWith("#")) { $header.Add($line); continue }
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    $parts = $line.Trim() -split '\s+'
    $exceptions[$parts[0]] = [pscustomobject]@{ Bytes = [int]$parts[1]; LongLines = [int]$parts[2] }
}

$problems = New-Object System.Collections.Generic.List[string]
$kept = New-Object System.Collections.Generic.List[string]
$stale = New-Object System.Collections.Generic.List[string]
foreach ($path in $paths) {
    $bytes = $utf8.GetByteCount($texts[$path])
    $prose = @(Get-Prose $texts[$path])
    $long = @($prose | Where-Object { $_.Text.Length -gt $maxLine -and $_.Text -notmatch '^\s*\|' })
    $allowedBytes = $maxBytes
    $allowedLong = 0
    if ($exceptions.ContainsKey($path)) {
        $entry = $exceptions[$path]
        $allowedBytes = [Math]::Max($entry.Bytes, $maxBytes)
        $allowedLong = $entry.LongLines
        $newBytes = [Math]::Max([Math]::Min($bytes, $allowedBytes), $maxBytes)
        $newLong = [Math]::Min($long.Count, $allowedLong)
        if ($newBytes -gt $maxBytes -or $newLong -gt 0) { $kept.Add("$path $newBytes $newLong") }
        if ($allowedBytes - $newBytes -gt $slack -or $newLong -lt $allowedLong -or ($newBytes -eq $maxBytes -and $newLong -eq 0)) {
            $needed = if ($newBytes -gt $maxBytes -or $newLong -gt 0) { "$path $newBytes $newLong" } else { "$path (remove it)" }
            $stale.Add($needed)
        }
    }

    if ($bytes -gt $allowedBytes) {
        $problems.Add("${path}: $bytes bytes, $allowedBytes allowed. Replace old text instead of adding to it, or move a part to its own file.")
    }
    if ($long.Count -gt $allowedLong) {
        $numbers = ($long | ForEach-Object { $_.Number }) -join ", "
        $problems.Add("${path}: $($long.Count) lines over $maxLine characters, $allowedLong allowed (lines $numbers). Split them: one thought a bullet.")
    }

    $folder = Split-Path $path -Parent
    foreach ($line in $prose) {
        $plain = $line.Text -replace '`[^`]*`', ''
        foreach ($match in [regex]::Matches($plain, '\]\(<?([^)>"]+?)>?(?:\s+"[^"]*")?\)')) {
            $link = [Uri]::UnescapeDataString($match.Groups[1].Value)
            if ($link -match '^[a-z]+:') { continue }
            $target, $anchor = $link -split '#', 2
            $full = if ($target) { [IO.Path]::GetFullPath((Join-Path (Join-Path $projectPath $folder) $target)) } else { Join-Path $projectPath $path }
            if (-not (Test-Path -LiteralPath $full)) {
                $problems.Add("${path}:$($line.Number): the link $link leads to no file.")
                continue
            }
            $linked = $full.Substring([Math]::Min($projectPath.Length + 1, $full.Length)).Replace("\", "/")
            if ($anchor -and $texts.ContainsKey($linked) -and (@(Get-Anchors $linked) -notcontains $anchor)) {
                $problems.Add("${path}:$($line.Number): the link $link names no heading.")
            }
        }
        foreach ($match in [regex]::Matches($line.Text, '(?<![\w/.-])docs/[\w./-]+\.md')) {
            if (-not (Test-Path -LiteralPath (Join-Path $projectPath $match.Value))) {
                $problems.Add("${path}:$($line.Number): there is no $($match.Value).")
            }
        }
    }
}
foreach ($path in $exceptions.Keys) {
    if (-not $texts.ContainsKey($path)) { $stale.Add("$path (remove it)") }
}

if ($Update) {
    [IO.File]::WriteAllText($exceptionsPath, ((@($header) + @($kept)) -join "`n") + "`n", $utf8)
    Write-Host "tools/check-docs-exceptions.txt is up to date."
}
elseif ($stale.Count -gt 0) {
    $problems.Add("tools/check-docs-exceptions.txt allows more than needed; run tools/check-docs.ps1 -Update, or write these lines, and commit it: $(($stale | Sort-Object) -join '; ').")
}

$total = ($paths | ForEach-Object { $utf8.GetByteCount($texts[$_]) } | Measure-Object -Sum).Sum
Write-Host "$($paths.Count) documents, $([Math]::Round($total / 1KB)) KB."
if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host $_ }
    exit 1
}
Write-Host "The sizes and the links are in order."
