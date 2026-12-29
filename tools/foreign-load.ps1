# Measures how much of the PC foreign processes take during a timed run, for tools/run-player-speed.ps1 and
# tools/run-editmode-tests.ps1, which dot-source it: once a second, from Start-ForeignLoad to its Stop(). Foreign is
# everything but the calling script and what it started, so another Unity counts too. Only the time in which the timed
# tests (category Performance) measured is judged, each test by itself: they print it as [Measured] lines (MeasuredTime).
# The code is in tools/foreign-load/, with its tests (dotnet test tools/foreign-load/Pit.ForeignLoad.Tests). After a change to
# it start a new PowerShell: one that has loaded it can't load it again.

# A test is noisy over one of these, on average while it measured. [Yura]: his PC at rest, L2 open, shows up to 12 and 9 %,
# a browser with a video 16 and more of the processor.
$foreignCpuLimit = 15
$foreignGpuLimit = 12

try {
    Add-Type -Path @(Get-ChildItem (Join-Path $PSScriptRoot "foreign-load") -Filter *.cs | ForEach-Object { $_.FullName })
} catch {
    throw "tools/foreign-load/ was not loaded. If it changed since this PowerShell started, start a new one. $_"
}

function Start-ForeignLoad {
    $reader = New-Object Pit.ForeignLoad.WindowsLoad
    $sampler = New-Object Pit.ForeignLoad.LoadSampler -ArgumentList $reader, $PID, ([Environment]::ProcessorCount), 1000
    $sampler.Start()
    $sampler
}

# The timed tests of a results file with the foreign load of each, from a sampler that was stopped.
function Get-TimedTests([xml]$results, $sampler) {
    $tests = New-Object Pit.ForeignLoad.TimedTests -ArgumentList $sampler.Record, $foreignCpuLimit, $foreignGpuLimit
    $timed = "ancestor-or-self::*[properties/property[@name='Category' and @value='Performance']]"
    foreach ($case in $results.SelectNodes("//test-case[(@result='Passed' or @result='Failed') and $timed]")) {
        $output = $case.SelectSingleNode("output")
        $text = if ($output) { $output.InnerText } else { "" }
        $failure = $case.SelectSingleNode("failure/message")
        $message = if ($failure) { $failure.InnerText } else { "" }
        $tests.Add((New-Object Pit.ForeignLoad.TimedTest -ArgumentList $case.fullname, $case.result, $case.GetAttribute("label"), $message, $text, $case.'start-time', $case.'end-time'))
    }
    $tests
}

function Format-Percent([double]$value) {
    if ([double]::IsNaN($value)) { "unknown" } else { $value.ToString("F1", [Globalization.CultureInfo]::InvariantCulture) + " %" }
}

function Format-ForeignLoad($load) {
    $culprits = @($load.Culprits | ForEach-Object { "$($_.Name) (processor $(Format-Percent $_.Cpu), graphics card $(Format-Percent $_.Gpu))" })
    $names = if ($culprits.Count -gt 0) { $culprits -join ", " } else { "none" }
    "processor $(Format-Percent $load.CpuAverage) on average, $(Format-Percent $load.CpuPeak) at most; graphics card $(Format-Percent $load.GpuAverage), $(Format-Percent $load.GpuPeak) at most; mostly $names"
}

# Prints the foreign load of a run and its noisy tests, and writes every reading to a .csv file. Nothing without timed tests.
function Write-ForeignLoad($tests, $sampler, [string]$path) {
    if ($tests.Count -eq 0) { return }
    $invariant = [Globalization.CultureInfo]::InvariantCulture
    if ($sampler.Error) {
        Write-Host "WARNING: the foreign load was not read to the end: $($sampler.Error)"
    }
    $load = $tests.Load
    Write-Host "Foreign load in $($load.Seconds.ToString("F0", $invariant)) s of measuring: $(Format-ForeignLoad $load). One reading took $($sampler.ReadMs.ToString("F1", $invariant)) ms. All of them: $path"
    if ($tests.Noisy.Count -gt 0) {
        Write-Host "NOISY RUN: foreign processes took too much of the PC while these measured. A broken ceiling there is no proof that the code got slower; the numbers are not for comparing:"
        foreach ($test in $tests.Noisy) {
            Write-Host "  $(if ($test.IsPassed) { "passed" } else { "FAILED" }) $($test.Name): $($tests.Excess($test)). In full: $(Format-ForeignLoad $test.Load)"
        }
    }
    if ($tests.Unmarked.Count -gt 0) {
        Write-Host "Judged as a whole, with their warm-up, for want of [Measured] lines (MeasuredTime):"
        $tests.Unmarked | ForEach-Object { Write-Host "  $($_.Name)" }
    }

    $lines = @("utc,seconds,processor,graphics card,culprits") + @($sampler.Record.Samples | ForEach-Object {
        $culprits = @($_.Culprits | Select-Object -First 5 | ForEach-Object { [string]::Format($invariant, "{0} {1:F1}/{2:F1}", $_.Name, $_.Cpu, $_.Gpu) }) -join "; "
        [string]::Format($invariant, "{0:o},{1:F2},{2:F2},{3:F2},""{4}""", $_.Time.From, ($_.Time.To - $_.Time.From).TotalSeconds, $_.Cpu, $_.Gpu, $culprits)
    })
    # Open in Excel it can't be written; the verdict stands without it.
    try {
        [IO.File]::WriteAllLines($path, [string[]]$lines)
    } catch {
        Write-Host "WARNING: the readings were not written: $($_.Exception.Message)"
    }
}
