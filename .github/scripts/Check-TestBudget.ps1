# Keeps the in-game test suites inside their time (CONTRIBUTING.md, "Which tests to run"): the quick suite at most
# 15 minutes of tests, the full suite at most 45, so with the game's start and a slow day they stay under 20 and 50.
# Tests/TestDurations.json holds how long each test took in the last full run; this script adds them up per suite.
#
#   .github/scripts/Check-TestBudget.ps1                          # both suites against their budgets (CI runs this)
#   .github/scripts/Check-TestBudget.ps1 -Suite quick -Tests RetryTest,TierLookTest   # how long a run will take
#   .github/scripts/Check-TestBudget.ps1 -UpdateFrom "$env:TEMP\CBC-languages\English.log"  # after a full run
#
# The check needs no game: it reads the [FullSuiteOnly] marks from Tests/*.cs and the times from the JSON file.
[CmdletBinding(DefaultParameterSetName = "Check")]
param(
    # Prints the minutes a run of this suite (with -Tests on top of the quick suite) takes, and checks nothing else
    [Parameter(ParameterSetName = "Estimate", Mandatory)] [ValidateSet("quick", "full")] [string] $Suite,
    [Parameter(ParameterSetName = "Estimate")] [string[]] $Tests = @(),
    # A MelonLoader log of a full run: writes each test's time ("<Test>: done in <N>s") to Tests/TestDurations.json
    [Parameter(ParameterSetName = "Update", Mandatory)] [string] $UpdateFrom
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "../..")
$durationsPath = Join-Path $root "Tests/TestDurations.json"

# Minutes of tests each suite may take. The game's start (about a minute) and runs a bit slower than the measured one
# fit between these and the limits: the quick suite under 20 minutes, the full suite under 50.
$QuickBudget = 15
$FullBudget = 45
# A quick run with the area's slow tests on top (-Tests) may take this long; past it, run the full suite instead
$QuickLimit = 20

function Get-SlowTests {
    # [FullSuiteOnly("...")] right above a class, maybe with other attributes between them
    $pattern = '\[FullSuiteOnly\("[^"]*"\)\]\s*(?:\[[^\]]*\]\s*)*(?:public\s+|internal\s+)?(?:sealed\s+)?(?:partial\s+)?class\s+(\w+)'
    Get-ChildItem (Join-Path $root "Tests") -Filter *.cs | ForEach-Object {
        [regex]::Matches((Get-Content $_.FullName -Raw), $pattern) | ForEach-Object { $_.Groups[1].Value }
    }
}

function Get-Durations {
    if (-not (Test-Path $durationsPath)) { throw "No ${durationsPath}: run the full suite and then -UpdateFrom its log" }
    $json = Get-Content $durationsPath -Raw | ConvertFrom-Json -AsHashtable
    $json["tests"]
}

function Get-Minutes([hashtable] $durations, [string[]] $names) {
    [math]::Round((($names | ForEach-Object { $durations[$_] } | Measure-Object -Sum).Sum) / 60, 1)
}

if ($PSCmdlet.ParameterSetName -eq "Update") {
    $lines = Get-Content $UpdateFrom
    $times = @{}
    foreach ($match in ($lines | Select-String '\[CustomBossChallenge\] (\w+): done in (\d+)s$')) {
        $times[$match.Matches[0].Groups[1].Value] = [int] $match.Matches[0].Groups[2].Value
    }
    $started = @($lines | Select-String '\[CustomBossChallenge\] (\w+): starting$').Count
    if ($times.Count -eq 0) { throw "${UpdateFrom} has no test times: is it a log of an in-game test run?" }
    if ($times.Count -lt $started) { throw "$UpdateFrom has $started tests that started but only $($times.Count) that finished" }
    $slow = @(Get-SlowTests)
    $missing = @($slow | Where-Object { -not $times.Contains($_) })
    if ($missing) { throw "${UpdateFrom} isn't a full run: it lacks $($missing -join ', ')" }

    $sorted = [ordered]@{}
    foreach ($name in ($times.Keys | Sort-Object)) { $sorted.Add($name, $times[$name]) }
    $json = [ordered]@{
        about = "Seconds each in-game test took in a full run; .github/scripts/Check-TestBudget.ps1 -UpdateFrom <log> writes it"
        measured = (Get-Item $UpdateFrom).LastWriteTime.ToString("yyyy-MM-dd")
        tests = $sorted
    }
    # LF line ends and a final newline, like the repo's other JSON files
    ($json | ConvertTo-Json -Depth 3) -replace "`r`n", "`n" | ForEach-Object { [IO.File]::WriteAllText($durationsPath, "$_`n") }
    Write-Host "Wrote the times of $($times.Count) tests to Tests/TestDurations.json"
    return
}

$durations = Get-Durations
$slow = @(Get-SlowTests)
$all = @($durations.Keys)
$quick = @($all | Where-Object { $_ -notin $slow })

if ($PSCmdlet.ParameterSetName -eq "Estimate") {
    $names = if ($Suite -eq "full") { if ($Tests) { $Tests } else { $all } } else { $quick + ($Tests | Where-Object { $_ -notin $quick }) }
    $unknown = @($names | Where-Object { -not $durations.ContainsKey($_) })
    $minutes = Get-Minutes $durations $names
    $text = "about $minutes min of tests"
    if ($unknown) { $text += " (no time measured yet for $($unknown -join ', '))" }
    if ($Suite -eq "quick" -and $Tests -and $minutes -gt $QuickLimit) {
        throw "The quick suite with $($Tests -join ', ') takes $text, more than ${QuickLimit}: run the full suite instead"
    }
    return $text
}

$quickMinutes = Get-Minutes $durations $quick
$fullMinutes = Get-Minutes $durations $all
Write-Host "Quick suite: $($quick.Count) tests, $quickMinutes min (budget $QuickBudget)"
Write-Host "Full suite:  $($all.Count) tests, $fullMinutes min (budget $FullBudget)"
Write-Host "Slowest:"
$durations.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 8 | ForEach-Object {
    Write-Host ("  {0,-32} {1,4}s {2}" -f $_.Key, $_.Value, $(if ($_.Key -in $slow) { "full only" } else { "quick" }))
}

$problems = @()
if ($quickMinutes -gt $QuickBudget) {
    $problems += "The quick suite takes $quickMinutes min, more than ${QuickBudget}: mark its slowest tests [FullSuiteOnly] or make them faster"
}
if ($fullMinutes -gt $FullBudget) {
    $problems += "The full suite takes $fullMinutes min, more than ${FullBudget}: make its slowest tests faster"
}

# Every test in the code has a time, and every time belongs to a test that is still there
$bases = @{}
$abstract = @()
Get-ChildItem (Join-Path $root "Tests") -Filter *.cs | ForEach-Object {
    [regex]::Matches((Get-Content $_.FullName -Raw), '(abstract\s+)?class\s+(\w+)\s*:\s*(\w+)') | ForEach-Object {
        $bases[$_.Groups[2].Value] = $_.Groups[3].Value
        if ($_.Groups[1].Success) { $abstract += $_.Groups[2].Value }
    }
}
function Test-IsTest([string] $name) {
    for ($base = $bases[$name]; $base; $base = $bases[$base]) { if ($base -eq "CustomBossTest") { return $true } }
    $false
}
$classes = @($bases.Keys | Where-Object { $_ -notin $abstract -and (Test-IsTest $_) })
$new = @($classes | Where-Object { -not $durations.ContainsKey($_) })
$gone = @($all | Where-Object { $_ -notin $classes })
if ($gone) { $problems += "Tests/TestDurations.json has tests the code no longer has: $($gone -join ', ')" }
if ($new) { Write-Warning "No time measured yet for $($new -join ', '): run the full suite and -UpdateFrom its log" }

if ($problems) {
    $problems | ForEach-Object { Write-Host "::error::$_" }
    exit 1
}
