# Builds this mod and runs its in-game tests, then says which passed. The game starts without a window, runs the tests and
# quits. Close the game first. Needs CustomBossChallenge.dll and Btd6ModHelper.dll in the game's Mods folder.
#
#   powershell -ExecutionPolicy Bypass -File Run-Tests.ps1
#   powershell -ExecutionPolicy Bypass -File Run-Tests.ps1 -Tests MyBossModGameTest,MyBossModSetupTest   # only these tests
#   powershell -ExecutionPolicy Bypass -File Run-Tests.ps1 -Game "D:\Games\BloonsTD6"    # the game somewhere else
#
# A run of all the tests also writes TestResults/ingame.json, the receipt a release needs (.github/scripts/Check-Release.ps1),
# when a clone of Custom Boss Challenge is next to the mod's folder (or where CbcRepo in the .csproj says).
#
# Works in Windows PowerShell 5.1 and PowerShell 7. The exit code is 0 only when tests ran and none failed or was skipped.
param(
    # Test class names to run; all of the mod's without
    [string[]] $Tests = @(),
    # The game's folder; without, the one the build uses (btd6.targets, above the mod's folder)
    [string] $Game = ""
)

$ErrorActionPreference = "Stop"

$project = @(Get-ChildItem -Path $PSScriptRoot -Filter *.csproj -File)
if ($project.Count -ne 1) { throw "Expected one .csproj next to this script, found $($project.Count)" }
[xml] $xml = Get-Content -Raw $project[0].FullName

function Get-Property([xml] $document, [string] $name) {
    $node = $document.SelectSingleNode("//*[local-name()='$name']")
    if ($node) { return $node.InnerText.Trim() }
    return ""
}

$mod = Get-Property $xml "AssemblyName"
if (-not $mod) { $mod = $project[0].BaseName }
# Mod Helper knows the mod by both its DLL's name and the name in ModHelperData.cs: when they differ, the tests aren't found
# or are counted under the other name
$data = Join-Path $PSScriptRoot "ModHelperData.cs"
if (Test-Path $data) {
    $match = [regex]::Match((Get-Content -Raw $data), 'const\s+string\s+Name\s*=\s*"([^"]*)"')
    if ($match.Success -and $match.Groups[1].Value -ne $mod) {
        throw "The csproj's AssemblyName is '$mod' but ModHelperData.Name is '$($match.Groups[1].Value)': give them the same name"
    }
}

# The build puts the DLL in the folder its BloonsTD6 property names, so the tests have to run there: a folder given here
# goes to the build too, and without one the build is asked for its own
$build = @($project[0].FullName)
if ($Game) {
    if (Test-Path $Game) { $Game = (Resolve-Path $Game).ProviderPath.TrimEnd('\') }
    $build += "-p:BloonsTD6=$Game"
}
else {
    $Game = "$(& dotnet msbuild $project[0].FullName -getProperty:BloonsTD6)".Trim()
}
$exe = if ($Game) { Join-Path $Game "BloonsTD6.exe" } else { "" }
if (-not $exe -or -not (Test-Path $exe)) { throw "No game found. Give its folder with -Game." }
# A game that has ended can stay on Windows' list of processes for a while
if (Get-Process BloonsTD6 -ErrorAction SilentlyContinue | Where-Object { -not $_.HasExited }) { throw "Close the game first." }

# Debug: a Release build leaves the tests out
& dotnet build @build -c Debug -v quiet --nologo
if ($LASTEXITCODE -ne 0) { throw "The mod didn't build" }

# Only this mod and the ones it is built against are loaded, so other mods can't change what the tests see
$loaded = @((Get-Property $xml "Dependencies") -split "[;,]" | ForEach-Object { $_.Trim() } | Where-Object { $_ })
$loaded = @($loaded + "CustomBossChallenge" + $mod | Select-Object -Unique)
$arguments = @("moddingDev", "-batchmode", "--modhelper.offline", "--modhelper.only=$($loaded -join ';');",
    "--modhelper.noaudio", "--modhelper.run", "-q", "test", "mod", $mod)

$log = Join-Path $Game "MelonLoader\Latest.log"
$started = Get-Date
# CBC's own test settings left in this shell from a run of its suite would change what runs (CBC_SUITE leaves tests out):
# they are cleared for the run and put back after it. CBC_LANGUAGE is kept, as it is how a run in another language is asked for.
$settings = @("CBC_TESTS", "CBC_SUITE", "CBC_FAST_FORWARD")
$before = @{}
foreach ($setting in $settings) {
    $before[$setting] = [Environment]::GetEnvironmentVariable($setting)
    [Environment]::SetEnvironmentVariable($setting, $null)
}
if ($Tests) { $env:CBC_TESTS = $Tests -join "," }
try {
    Write-Host "Running the tests of $mod. The game starts without a window; this takes a minute or more."
    if ($env:CBC_LANGUAGE) { Write-Host "In $($env:CBC_LANGUAGE), as CBC_LANGUAGE says." }
    Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $Game -Wait
}
finally {
    foreach ($setting in $settings) { [Environment]::SetEnvironmentVariable($setting, $before[$setting]) }
}

if (-not (Test-Path $log) -or (Get-Item $log).LastWriteTime -lt $started) { throw "The game wrote no log: $log" }
$lines = Get-Content $log -Encoding UTF8
$name = [regex]::Escape($mod)
# A test left out by -Tests is reported as succeeded too: only those that started count
$ran = @($lines | Select-String '\[CustomBossChallenge\] (\w+): starting$' | ForEach-Object { $_.Matches[0].Groups[1].Value })
# A test that called Skip is reported as succeeded by Mod Helper, but didn't check what it normally checks
$skipped = @($lines | Select-String '\[CustomBossChallenge\] (\w+): skipped: ' | ForEach-Object { $_.Matches[0].Groups[1].Value } |
    Select-Object -Unique)
$passed = @($lines | Select-String "\] $name-(\w+) succeeded$" | ForEach-Object { $_.Matches[0].Groups[1].Value } |
    Where-Object { $ran -contains $_ -and $skipped -notcontains $_ })
$failed = @($lines | Select-String "\] $name-(\w+) failed$" | ForEach-Object { $_.Matches[0].Groups[1].Value })
$finished = @($lines | Select-String 'Ran \d+ test\(s\)').Count -gt 0

Write-Host ""
foreach ($test in $passed) { Write-Host "  passed  $test" }
foreach ($test in $skipped) { Write-Host "  skipped $test" }
foreach ($test in $failed) { Write-Host "  FAILED  $test" }
Write-Host "$($passed.Count) passed, $($skipped.Count) skipped, $($failed.Count) failed. The log: $log"

# Written by Custom Boss Challenge when the game quits, only for a run of every test on a build that knows its source
$receipt = Join-Path $PSScriptRoot "TestResults\ingame.json"
if ((Test-Path $receipt) -and (Get-Item $receipt).LastWriteTime -ge $started) {
    $suite = ([System.IO.File]::ReadAllText($receipt) | ConvertFrom-Json).suite
    if ($failed.Count + $skipped.Count -gt 0) { Write-Host "The receipt says so too: a release needs a run where every test passed." }
    elseif ($suite -eq "full") { Write-Host "The receipt: $receipt. Commit it with the version before a release." }
    else { Write-Host "The receipt is of a $suite run: a release needs one of all the tests (without -Tests)." }
}
else {
    $cbcRepo = "$(& dotnet msbuild $project[0].FullName -getProperty:CbcRepo)".Trim()
    if (-not $cbcRepo -or -not (Test-Path (Join-Path $cbcRepo "tools\BossModTests.targets"))) {
        Write-Host "No receipt was written: that takes a clone of Custom Boss Challenge's repository in $cbcRepo (CbcRepo in the .csproj). Only a release needs it."
    }
    else { Write-Host "No receipt was written: the log says why. Only a release needs it." }
}

if (-not $finished) { Write-Host "The run didn't finish: look in the log for why."; exit 1 }
if ($passed.Count + $skipped.Count + $failed.Count -eq 0) { Write-Host "No test ran: check the names given with -Tests, and the log."; exit 1 }
if ($failed.Count -gt 0) { exit 1 }
if ($skipped.Count -gt 0) { Write-Host "Skipped tests checked nothing: the log says why."; exit 1 }
exit 0
