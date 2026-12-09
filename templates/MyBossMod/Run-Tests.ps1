# Builds this mod and runs its in-game tests, then says which passed. The game starts without a window, runs the tests and
# quits. Close the game first. Needs CustomBossChallenge.dll and Btd6ModHelper.dll in the game's Mods folder.
#
#   powershell -ExecutionPolicy Bypass -File Run-Tests.ps1
#   powershell -ExecutionPolicy Bypass -File Run-Tests.ps1 -Tests MyBossModGameTest,MyBossModSetupTest   # only these tests
#   powershell -ExecutionPolicy Bypass -File Run-Tests.ps1 -Game "D:\Games\BloonsTD6"    # the game somewhere else
#
# Works in Windows PowerShell 5.1 and PowerShell 7. The exit code is 0 only when tests ran and none failed.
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
if (Get-Process BloonsTD6 -ErrorAction SilentlyContinue) { throw "Close the game first." }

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
$env:CBC_TESTS = if ($Tests) { $Tests -join "," } else { $null }
try {
    Write-Host "Running the tests of $mod. The game starts without a window; this takes a minute or more."
    Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $Game -Wait
}
finally {
    Remove-Item Env:CBC_TESTS -ErrorAction SilentlyContinue
}

if (-not (Test-Path $log) -or (Get-Item $log).LastWriteTime -lt $started) { throw "The game wrote no log: $log" }
$lines = Get-Content $log -Encoding UTF8
$name = [regex]::Escape($mod)
# A test left out by -Tests is reported as succeeded too: only those that started count
$ran = @($lines | Select-String '\[CustomBossChallenge\] (\w+): starting$' | ForEach-Object { $_.Matches[0].Groups[1].Value })
$passed = @($lines | Select-String "\] $name-(\w+) succeeded$" | ForEach-Object { $_.Matches[0].Groups[1].Value } |
    Where-Object { $ran -contains $_ })
$failed = @($lines | Select-String "\] $name-(\w+) failed$" | ForEach-Object { $_.Matches[0].Groups[1].Value })
$finished = @($lines | Select-String 'Ran \d+ test\(s\)').Count -gt 0

Write-Host ""
foreach ($test in $passed) { Write-Host "  passed  $test" }
foreach ($test in $failed) { Write-Host "  FAILED  $test" }
Write-Host "$($passed.Count) passed, $($failed.Count) failed. The log: $log"

if (-not $finished) { Write-Host "The run didn't finish: look in the log for why."; exit 1 }
if ($passed.Count + $failed.Count -eq 0) { Write-Host "No test ran: check the names given with -Tests, and the log."; exit 1 }
if ($failed.Count -gt 0) { exit 1 }
exit 0
