# Builds the C# examples of docs/boss-mods.md, docs/boss-recipes.md and docs/boss-tutorial.md together with the boss mod template, so that an
# example that no longer compiles (a member that was renamed, a context that lacks what the text says it has) fails a
# build instead of the first mod maker who copies it. The missing Frame on the contexts was found by writing a boss from
# the docs; this is that, without the boss.
#
#   .github/scripts/Check-DocSnippets.ps1 -Destination "C:\Users\me\Documents\BTD6 Mod Sources"
#
# -Destination is the folder with btd6.targets in it (the template imports it from the folder above itself), and the game
# folder it names, or -BloonsTD6, needs a build of CustomBossChallenge.dll in its Mods folder (a Release build of the repo
# puts it there, as build.yml does). The template is copied to <Destination>/DocCheckMod and the folder is removed again.
#
# Which examples are built (a ```csharp block of the docs):
# - one that starts with a member (public, protected, private, internal, static, an attribute, or comments before one) is
#   a member of a boss class; the blocks of one section share a class, so an example may use the constant the one before
#   it made, and a block that would override what an earlier one of the section did starts a class of its own. The tutorial
#   builds one boss all the way, so all its blocks share one;
# - one with a class (public class X : BossModTest) is built as it is;
# - "using ..." lines are moved to the top of the file;
# - <!-- snippet: BossTickContext context --> on the line before a block builds its statements in a method with that
#   parameter list (<!-- snippet: --> with none), for the examples that are a few lines of a hook;
# - any other block, with statements that need more than that, is listed as skipped, not built.
# Names an example uses without saying what they are (TakeCash, Dash) are in $Stubs below.
# Works in Windows PowerShell 5.1 and PowerShell 7, on Windows and Linux.
param(
    [Parameter(Mandatory = $true)] [string] $Destination,
    [string] $BloonsTD6,
    [string] $Root,
    [switch] $Keep
)

$ErrorActionPreference = "Stop"
if (-not $Root) { $Root = Join-Path $PSScriptRoot "../.." }
$Root = (Resolve-Path $Root).Path
$Destination = (Resolve-Path $Destination).Path
if (-not (Test-Path (Join-Path $Destination "btd6.targets"))) { throw "There is no btd6.targets in $Destination" }

$docs = @("docs/boss-recipes.md", "docs/boss-mods.md", "docs/boss-tutorial.md")
$oneBoss = @("docs/boss-tutorial.md")

# Methods the examples call and the text doesn't show (an example says what it needs, not how it is done)
$Stubs = @'
    private int attackNumber;
    private void Log(string message) { }
    private void TakeCash() { }
    private void Dash(Il2CppAssets.Scripts.Simulation.Bloons.Bloon bloon) { }
'@

# The usings every example may rely on: the ones docs/boss-mods.md lists, and the template's
$Usings = New-Object System.Collections.Generic.SortedSet[string]
foreach ($u in @(
        "System", "System.Collections", "System.Collections.Generic", "System.Linq", "BTD_Mod_Helper", "BTD_Mod_Helper.Api", "BTD_Mod_Helper.Api.Enums",
        "BTD_Mod_Helper.Extensions", "CustomBossChallenge.Api", "CustomBossChallenge.Api.Testing", "Il2Cpp", "Il2CppAssets.Scripts.Data.Boss",
        "Il2CppAssets.Scripts.Models", "Il2CppAssets.Scripts.Models.Bloons", "Il2CppAssets.Scripts.Models.TowerSets", "Il2CppAssets.Scripts.Simulation.Towers", "Il2CppAssets.Scripts.Unity",
        "Il2CppAssets.Scripts.Unity.UI_New.InGame")) { [void]$Usings.Add($u) }

$classes = New-Object System.Collections.Generic.List[object]
$types = New-Object System.Collections.Generic.List[string]
$built = 0
$skipped = New-Object System.Collections.Generic.List[string]
$classNumber = 0

function Start-Class {
    $script:classNumber++
    $new = @{ Name = "Snippets$($script:classNumber)"; Body = (New-Object System.Text.StringBuilder); Overrides = (New-Object System.Collections.Generic.HashSet[string]) }
    $script:classes.Add($new)
    return $new
}

foreach ($doc in $docs) {
    $lines = [System.IO.File]::ReadAllText((Join-Path $Root $doc)).Replace("`r`n", "`n").Split("`n")
    $section = ""
    $class = $null
    $i = 0
    while ($i -lt $lines.Count) {
        $line = $lines[$i]
        if ($line -match '^##+ (.*)$') { $section = $Matches[1]; if ($doc -notin $oneBoss) { $class = $null } }
        if ($line -match '^```csharp\s*$') {
            $hint = $null
            if ($i -gt 0 -and $lines[$i - 1] -match '^<!-- snippet:(.*)-->\s*$') { $hint = $Matches[1].Trim() }
            $start = $i + 1
            $i++
            $block = New-Object System.Collections.Generic.List[string]
            while ($i -lt $lines.Count -and $lines[$i] -notmatch '^```\s*$') { $block.Add($lines[$i]); $i++ }
            $where = "$doc, section '$section', line $start"

            # using lines go to the top
            $code = New-Object System.Collections.Generic.List[string]
            foreach ($l in $block) {
                if ($l -match '^using ([A-Za-z0-9_.]+);') { [void]$Usings.Add($Matches[1]) } else { $code.Add($l) }
            }
            $text = ($code -join "`n").Trim("`n")
            if ($text.Trim() -eq "") { $i++; continue }
            $code = $text.Split("`n")

            $firstReal = $code | Where-Object { $_.Trim() -ne "" -and $_.Trim() -notlike "//*" } | Select-Object -First 1
            $isType = $firstReal -match '^(public|internal)\s+(sealed\s+|abstract\s+|static\s+)*class '
            $isMember = $firstReal -match '^(public|protected|private|internal|static|override|\[)'
            $hasStatement = $code | Where-Object { $_ -match '^(var|foreach|if|for|while|return)\b' } | Select-Object -First 1

            if ($null -ne $hint) {
                if (-not $class) { $class = Start-Class }
                $indented = ($code | ForEach-Object { "        $_" }) -join "`n"
                [void]$class.Body.AppendLine("    private void Snippet$($built)($hint)`n    {`n$indented`n    }`n")
                $built++
            }
            elseif ($isType) {
                $types.Add($text)
                $built++
            }
            elseif ($isMember -and -not $hasStatement) {
                # A member that overrides what an earlier example of the section did starts a class of its own
                $names = @([regex]::Matches($text, '(?m)^\s*(?:public|protected)\s+override\s+[^=({]*?\b(\w+)\s*(?:\(|=>)') | ForEach-Object { $_.Groups[1].Value })
                $again = @($names | Where-Object { $class -and $class.Overrides.Contains($_) })
                if ($again.Count -gt 0 -and $doc -in $oneBoss) { throw "$where overrides $($again -join ', ') again: a step of the tutorial that replaces one before it breaks the boss made of them all" }
                if ($again.Count -gt 0) { $class = $null }
                if (-not $class) { $class = Start-Class }
                foreach ($n in $names) { [void]$class.Overrides.Add($n) }
                [void]$class.Body.AppendLine((($code | ForEach-Object { if ($_ -eq "") { "" } else { "    $_" } }) -join "`n") + "`n")
                $built++
            }
            else {
                $skipped.Add("$where (statements: add <!-- snippet: ... --> before it to have it built)")
            }
        }
        $i++
    }
}

$out = New-Object System.Text.StringBuilder
[void]$out.AppendLine("// Made by .github/scripts/Check-DocSnippets.ps1 from the examples of the docs: not part of the template")
foreach ($u in $Usings) { [void]$out.AppendLine("using $u;") }
[void]$out.AppendLine("")
[void]$out.AppendLine("#nullable enable")
[void]$out.AppendLine("#pragma warning disable CS0169, CS0649")
[void]$out.AppendLine("namespace MyBossMod;")
[void]$out.AppendLine("")
foreach ($c in $classes) {
    [void]$out.AppendLine("// abstract, so the boss needs none of the members a boss must have")
    [void]$out.AppendLine("public abstract class $($c.Name) : ModCustomBoss")
    [void]$out.AppendLine("{")
    [void]$out.Append($c.Body.ToString())
    [void]$out.AppendLine($Stubs)
    [void]$out.AppendLine("}")
    [void]$out.AppendLine("")
}
foreach ($t in $types) { [void]$out.AppendLine($t); [void]$out.AppendLine("") }

Write-Host "Examples built: $built, in $($classes.Count) boss classes and $($types.Count) other types"
foreach ($s in $skipped) { Write-Host "  skipped: $s" }
if ($built -lt 10) { throw "Only $built examples were found: has the format of the docs changed?" }

$target = Join-Path $Destination "DocCheckMod"
if (Test-Path $target) { Remove-Item -Recurse -Force $target }
New-Item -ItemType Directory -Path $target | Out-Null
$template = Join-Path $Root "templates/MyBossMod"
Get-ChildItem -Path $template -Recurse -Force -File | Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } | ForEach-Object {
    $relative = $_.FullName.Substring($template.Length).TrimStart([char[]]@([char]92, [char]47))
    $newPath = Join-Path $target $relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $newPath) -Force | Out-Null
    Copy-Item $_.FullName $newPath
}
[System.IO.File]::WriteAllText((Join-Path $target "DocSnippets.g.cs"), $out.ToString(), (New-Object System.Text.UTF8Encoding($false)))

try {
    # Only compiled: a whole build puts its DLL in the game's Mods, where it would be a boss in the player's game
    $arguments = @("build", "-c", "Release", "-nologo", "-v", "quiet", "-restore", "-t:Compile")
    if ($BloonsTD6) { $arguments += "-p:BloonsTD6=$BloonsTD6" }
    $arguments += (Join-Path $target "MyBossMod.csproj")
    & dotnet @arguments
    if ($LASTEXITCODE -ne 0) {
        Write-Host "::error::An example of the docs doesn't build with the template (see above; the file made is DocSnippets.g.cs in $target)"
        $Keep = $true
        exit 1
    }
    Write-Host "The template and the examples of the docs build."
}
finally {
    if (-not $Keep) { Remove-Item -Recurse -Force $target -ErrorAction SilentlyContinue }
}
