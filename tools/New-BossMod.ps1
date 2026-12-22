# Starts a boss mod from templates/MyBossMod: copies it and renames everything that says MyBoss / MyBossMod.
# Usage (-Host is the game boss it is made from, -Owner your GitHub name):
#   powershell -ExecutionPolicy Bypass -File tools/New-BossMod.ps1 -Name Frostbite -Host Lych
#   powershell -ExecutionPolicy Bypass -File tools/New-BossMod.ps1 -Name Frostbite -Owner my-github-name -Destination "C:\Users\me\Documents\BTD6 Mod Sources"
# Makes <Destination>\<Name>Mod, with the boss class <Name>. The destination is the "BTD6 Mod Sources" folder (the one
# with btd6.targets in it), by default the folder above this repository.
# Compatible with Windows PowerShell 5.1.
param(
    # The boss's name: what setups and share codes store, and the name of the boss class. The mod is called <Name>Mod.
    [Parameter(Mandatory = $true)][string]$Name,
    # The game boss it is made from
    [Alias('Host')][ValidateSet('Bloonarius', 'Lych', 'Vortex', 'Dreadbloon', 'Phayze', 'Blastapopoulos')][string]$HostBoss = 'Bloonarius',
    # Your GitHub name, for ModHelperData.cs
    [string]$Owner = 'your-github-name',
    [string]$Destination
)

$ErrorActionPreference = 'Stop'

# Not a default in param(): Windows PowerShell 5.1 leaves $PSScriptRoot empty there
if (-not $Destination) { $Destination = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }

# The rules of a BossName (docs/boss-mods.md): CBC refuses the boss otherwise, so say so now
if ($Name -notmatch '^[A-Za-z][A-Za-z0-9]*$') { throw "Name must be letters and digits, starting with a letter: '$Name'" }
if ($Name.Length -gt 32) { throw "Name can be at most 32 characters: '$Name'" }
if ($Name -match '[0-9]$' -or $Name -match 'Elite$') { throw "Name must not end with a digit or 'Elite': '$Name'" }
# The game's bosses, CBC's own words and the bloons the game's bosses bring (BossRegistry.GameBloonNames)
$reserved = 'random', 'default', 'chimpsboss', 'chimpsbloonarius',
    'bloonarius', 'lych', 'vortex', 'dreadbloon', 'phayze', 'blastapopoulos', 'diamondback',
    'diamondbackdiamondbloon', 'diamondbackhead', 'diamondbackmiddle', 'diamondbacktail', 'dreadrockbloon',
    'dreadrockbloonstandard', 'minilych', 'tombstone'
if ($reserved -contains $Name) { throw "'$Name' is a reserved name" }
if ($Name -match 'Mod$') { throw "Name should not end with 'Mod': the mod is called $($Name)Mod" }

$modName = "${Name}Mod"
$template = Join-Path (Split-Path -Parent $PSScriptRoot) 'templates/MyBossMod'
$target = Join-Path $Destination $modName
if (-not (Test-Path $template)) { throw "The template is missing: $template" }
if (Test-Path $target) { throw "$target already exists" }

New-Item -ItemType Directory -Path $target | Out-Null
# bin and obj are build output: leave them out
Get-ChildItem -Path $template -Recurse -Force -File |
    Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } |
    ForEach-Object {
        $relative = $_.FullName.Substring($template.Length).TrimStart('\', '/')
        # MyBossMod first: MyBoss is part of it
        $newRelative = $relative.Replace('MyBossMod', $modName).Replace('MyBoss', $Name)
        $newPath = Join-Path $target $newRelative
        New-Item -ItemType Directory -Path (Split-Path -Parent $newPath) -Force | Out-Null

        $bytes = [System.IO.File]::ReadAllBytes($_.FullName)
        if ($_.Extension -in '.cs', '.csproj', '.json', '.ps1', '.md', '.txt', '.yml', '.toml', '.gitignore' -or $_.Name -eq '.gitignore') {
            $text = [System.Text.Encoding]::UTF8.GetString($bytes)
            # The template's own to-do, done by this script
            $text = $text.Replace(', and rename what says MyBoss.', '.')
            $text = $text.Replace('MyBossMod', $modName).Replace('MyBoss', $Name)
            $text = $text.Replace('BossType.Bloonarius', "BossType.$HostBoss")
            $text = $text.Replace('your-github-name', $Owner)
            $text = $text.Replace('made from Bloonarius.', "made from $HostBoss.")
            [System.IO.File]::WriteAllBytes($newPath, (New-Object System.Text.UTF8Encoding($false)).GetBytes($text))
        }
        else {
            [System.IO.File]::WriteAllBytes($newPath, $bytes)
        }
    }

Write-Host "Made $target"
Write-Host "  boss: $Name ($HostBoss), mod: $modName"
Write-Host "Next: cd `"$target`"; dotnet build"
Write-Host "Write what your boss does in README.md, ModHelperData.cs (Description) and thunderstore.toml: players read them"
Write-Host "To build and release it on GitHub: docs/boss-mods.md, `"Building and releasing on GitHub`""
if (-not (Test-Path (Join-Path $Destination 'btd6.targets'))) {
    Write-Warning "There is no btd6.targets in $Destination. Put the mod in your 'BTD6 Mod Sources' folder, or pass -Destination."
}
if (-not (Test-Path (Join-Path $Destination 'CustomBossChallenge/tools/BossModTests.targets'))) {
    Write-Warning "There is no clone of CustomBossChallenge in $Destination. Without one the in-game tests write no receipt, which a release needs: set CbcRepo in $modName.csproj to where this clone is."
}
