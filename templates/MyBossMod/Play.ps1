# Builds this mod and starts the game with a tier of the boss on the map, to see what a change does. Close the game first.
# Needs CustomBossChallenge.dll 2.19.0 or newer and Btd6ModHelper.dll in the game's Mods folder.
#
#   powershell -ExecutionPolicy Bypass -File Play.ps1
#   powershell -ExecutionPolicy Bypass -File Play.ps1 -Tier 3 -Elite -Map Cubism
#   powershell -ExecutionPolicy Bypass -File Play.ps1 -Health 0.1 -Speed 0.3      # one that is beaten soon, and is slow
#
# In the game, F8 opens Mod Helper's console: "boss skull" takes the boss to its next skull, "boss state" says what its hooks
# have done, and "boss" lists the rest. Your own unfinished custom game is left alone.
#
# Works in Windows PowerShell 5.1 and PowerShell 7.
param(
    [ValidateRange(1, 10)] [int] $Tier = 1,
    [switch] $Elite,
    # The map, by the game's name for it; its tutorial map without
    [string] $Map = "",
    # The match's Boss Health and Boss Speed, 1 for the boss's own
    [double] $Health = 1,
    [double] $Speed = 1,
    [switch] $Chimps,
    # The boss's BossName, when the mod has several
    [string] $Boss = "",
    # The game's folder; without, the one the build uses (btd6.targets, above the mod's folder)
    [string] $Game = "",
    # Your other mods too; without, only this one and what it needs, which starts faster
    [switch] $AllMods
)

$ErrorActionPreference = "Stop"

$project = @(Get-ChildItem -Path $PSScriptRoot -Filter *.csproj -File)
if ($project.Count -ne 1) { throw "Expected one .csproj next to this script, found $($project.Count)" }

if (-not $Boss) {
    $names = @(Get-ChildItem -Path $PSScriptRoot -Filter *.cs -File -Recurse | Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } |
        ForEach-Object { [regex]::Matches([System.IO.File]::ReadAllText($_.FullName), 'override\s+string\s+BossName\s*=>\s*"([^"]+)"') } |
        ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique)
    if ($names.Count -ne 1) { throw "Say which boss with -Boss: the mod has $($names.Count) ($($names -join ', '))" }
    $Boss = $names[0]
}

$build = @($project[0].FullName)
if ($Game) {
    if (Test-Path $Game) { $Game = (Resolve-Path $Game).ProviderPath.TrimEnd('\') }
    $build += "-p:BloonsTD6=$Game"
}
else { $Game = "$(& dotnet msbuild $project[0].FullName -getProperty:BloonsTD6)".Trim() }
$exe = if ($Game) { Join-Path $Game "BloonsTD6.exe" } else { "" }
if (-not $exe -or -not (Test-Path $exe)) { throw "No game found. Give its folder with -Game." }
if (Get-Process BloonsTD6 -ErrorAction SilentlyContinue | Where-Object { -not $_.HasExited }) { throw "Close the game first." }

& dotnet build @build -c Debug -v quiet --nologo
if ($LASTEXITCODE -ne 0) { throw "The mod didn't build" }

$invariant = [System.Globalization.CultureInfo]::InvariantCulture
# With "=", each option is a word of its own: MelonLoader doesn't start when the same word is there twice, as in "--tier 1 --health 1"
$play = @("boss", "play", $Boss, "--tier=$Tier", "--health=$($Health.ToString($invariant))", "--speed=$($Speed.ToString($invariant))")
if ($Elite) { $play += "--elite" }
if ($Chimps) { $play += "--chimps" }
if ($Map) { $play += "--map=$Map" }

$arguments = @("moddingDev")
if (-not $AllMods) {
    [xml] $xml = [System.IO.File]::ReadAllText($project[0].FullName)
    $values = foreach ($name in "Dependencies", "AssemblyName") {
        $node = $xml.SelectSingleNode("//*[local-name()='$name']")
        if ($node) { $node.InnerText -split "[;,]" | ForEach-Object { $_.Trim() } | Where-Object { $_ } }
    }
    $loaded = @(@($values) + "CustomBossChallenge" + $(if (-not $xml.SelectSingleNode("//*[local-name()='AssemblyName']")) { $project[0].BaseName }) |
        Where-Object { $_ } | Select-Object -Unique)
    $arguments += "--modhelper.only=$($loaded -join ';');"
}
Write-Host "Starting a game with $Boss, tier $Tier. F8 opens the console; its command ""boss"" lists what it can do."
Start-Process -FilePath $exe -ArgumentList ($arguments + "--modhelper.run" + $play) -WorkingDirectory $Game
