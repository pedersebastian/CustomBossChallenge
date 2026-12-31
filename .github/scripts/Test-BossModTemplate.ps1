# Tests what a boss mod made from templates/MyBossMod needs to be built and released on GitHub (#502), without the game:
# - tools/New-BossMod.ps1 renames everything, the workflow included;
# - the template's Check-Release.ps1 lets a release that is right through, and stops each thing that is wrong with one;
# - the template builds against the same game assemblies as this repository, and at least its MelonLoader and Mod Helper:
#   GitHub never runs the template's workflow here, so nothing else would notice that they were left behind.
# That the template compiles is for build.yml (Check-DocSnippets.ps1 and the step after it).
# Works in Windows PowerShell 5.1 and PowerShell 7, on Windows and Linux.
param([string] $Root)

$ErrorActionPreference = "Stop"
if (-not $Root) { $Root = Join-Path $PSScriptRoot "../.." }
$Root = (Resolve-Path $Root).Path
$problems = New-Object System.Collections.Generic.List[string]

function Assert-That([bool] $ok, [string] $what) {
    if ($ok) { Write-Host "  ok    $what"; return }
    $problems.Add($what)
    Write-Host "::error::$what"
}

function Read-Text([string] $path) { return [System.IO.File]::ReadAllText($path) }
function Write-Text([string] $path, [string] $text) {
    New-Item -ItemType Directory -Force (Split-Path -Parent $path) | Out-Null
    [System.IO.File]::WriteAllText($path, $text, (New-Object System.Text.UTF8Encoding($false)))
}

Write-Host "What the template is built with"
$template = Join-Path $Root "templates/MyBossMod"
function Get-Pin([string] $folder, [string] $file, [string] $pattern) {
    $match = [regex]::Match((Read-Text (Join-Path $folder $file)), $pattern)
    if (-not $match.Success) { throw "Nothing matches $pattern in $file of $folder" }
    return $match.Groups[1].Value
}
$ref = '(?m)^\s*CI_DEPENDENCIES_REF: ([0-9a-f]{40})\s*$'
$own = Get-Pin $Root ".github/workflows/build.yml" $ref
$its = Get-Pin $template ".github/workflows/build.yml" $ref
Assert-That ($its -eq $own) "the template's CI_DEPENDENCIES_REF ($its) is this repository's ($own)"
foreach ($name in "LavaGang-MelonLoader", "doombubbles-Btd6ModHelper") {
    $pattern = '(?m)^' + $name + ' *= *"([^"]+)"'
    $own = Get-Pin $Root "thunderstore.toml" $pattern
    $its = Get-Pin $template "thunderstore.toml" $pattern
    Assert-That ([version]$its -ge [version]$own) "the template's $name ($its) is at least this repository's ($own)"
}

$pattern = 'WorksOnVersion = "([^"]+)"'
$own = Get-Pin $Root "ModHelperData.cs" $pattern
$its = Get-Pin $template "ModHelperData.cs" $pattern
Assert-That ($its -eq $own) "the template's WorksOnVersion ($its) is this repository's ($own)"

Write-Host "The names New-BossMod.ps1 refuses"
# The bloons the game's bosses bring: the registry refuses a boss with such a name, so the tool has to as well
$names = Get-Pin $Root "Config/BossRegistry.cs" '(?s)GameBloonNames = new HashSet<string>\([^)]*\)\s*\{(.*?)\}'
$refused = Get-Pin $Root "tools/New-BossMod.ps1" "(?s)[$]reserved = (.*?)\r?\nif"
$missing = @([regex]::Matches($names, '"(\w+)"') | ForEach-Object { $_.Groups[1].Value } | Where-Object { $refused -notmatch "'$_'" })
Assert-That ($names -match '"' -and $missing.Count -eq 0) "it refuses every name of BossRegistry.GameBloonNames ($($missing -join ', '))"

$work = Join-Path ([System.IO.Path]::GetTempPath()) "cbc-template-$([System.IO.Path]::GetRandomFileName())"
New-Item -ItemType Directory $work | Out-Null
try {
    Write-Host "A mod made with New-BossMod.ps1"
    & (Join-Path $Root "tools/New-BossMod.ps1") -Name Frostbite -Host Lych -Owner some-owner -Destination $work 3>$null 6>$null
    $mod = Join-Path $work "FrostbiteMod"
    $files = @(Get-ChildItem -Path $mod -Recurse -Force -File)
    $left = @($files | Where-Object { $_.Name -match 'MyBoss' -or (Read-Text $_.FullName) -match 'MyBoss|your-github-name' } | ForEach-Object { $_.Name })
    Assert-That ($left.Count -eq 0) "no file still says MyBoss or your-github-name ($($left -join ', '))"
    foreach ($file in ".github/workflows/build.yml", ".github/scripts/Check-Release.ps1", ".github/dependabot.yml", "thunderstore.toml", "CHANGELOG.md", "README.md") {
        Assert-That (Test-Path (Join-Path $mod $file)) "it has $file"
    }
    Assert-That ((Read-Text (Join-Path $mod ".github/workflows/build.yml")) -match '(?m)^\s*DLL_NAME: FrostbiteMod\.dll\s*$') "its workflow releases FrostbiteMod.dll"
    Assert-That ((Read-Text (Join-Path $mod "Frostbite.cs")) -match 'MinCbcVersion => "\d+\.\d+\.\d+"') "its boss has a MinCbcVersion for the workflow to read"

    $readme = Read-Text (Join-Path $mod "README.md")
    Assert-That ($readme -match 'made from Lych\.' -and $readme -match 'github\.com/some-owner/FrostbiteMod/releases') "its README has its host and where to download it"

    # Mod Helper looks for CBC by exactly these names, and version 3.6.9, the oldest the template allows, reads the field with
    # this pattern: a comment on the same line hides it
    $data = Read-Text (Join-Path $mod "ModHelperData.cs")
    $needs = [regex]::Match($data, '\bDependencies\s*=\s*"(.+)";?[\n\r]+').Groups[1].Value
    $cbc = "$(Get-Pin $Root "ModHelperData.cs" 'RepoOwner = "([^"]+)"')/$(Get-Pin $Root "ModHelperData.cs" 'RepoName = "([^"]+)"')"
    Assert-That ($needs -ceq $cbc) "Mod Helper reads that it needs $cbc ($needs)"

    Write-Host "Its release check"
    $hashScript = Join-Path $Root ".github/scripts/Get-SourceHash.ps1"
    $check = Join-Path $mod ".github/scripts/Check-Release.ps1"
    $receipt = Join-Path $mod "TestResults/ingame.json"
    # The PowerShell that runs this one: the check ends with exit, and it has to work in both
    $shell = (Get-Process -Id $PID).Path

    # Changes a release that is right, checks it, and puts it back. $says is what the check has to say; empty: it passes.
    function Test-Release([string] $what, [string] $says, [string] $tag = "1.0.0", [hashtable] $receiptChange = @{},
        [string] $file = "", [string] $from = "", [string] $to = "", [switch] $noReceipt) {
        $good = [ordered]@{
            mod = "FrostbiteMod"; modVersion = "1.0.0"; gameVersion = "58.2"; commit = "abc"; dirty = $false
            sourceHash = "$(& $hashScript -Root $mod)"; suite = "full"; language = "English"; passed = 2
            failed = @(); skipped = @{}; onRequest = @{}
        }
        foreach ($key in $receiptChange.Keys) { $good[$key] = $receiptChange[$key] }
        if ($noReceipt) { Remove-Item $receipt -ErrorAction SilentlyContinue }
        else { Write-Text $receipt ($good | ConvertTo-Json) }
        $path = if ($file) { Join-Path $mod $file } else { "" }
        $before = if ($file) { Read-Text $path } else { "" }
        if ($file) {
            if (-not $before.Contains($from)) { throw "$file doesn't say '$from'" }
            Write-Text $path $before.Replace($from, $to)
        }
        try {
            $output = (& $shell -NoProfile -ExecutionPolicy Bypass -File $check -Tag $tag -SourceHashScript $hashScript) -join "`n"
            $passed = $LASTEXITCODE -eq 0
        }
        finally { if ($file) { Write-Text $path $before } }
        if (-not $says) { Assert-That $passed "$what is released$(if (-not $passed) { ": $output" })" }
        else { Assert-That (-not $passed -and $output -match $says) "$what is stopped$(if ($passed -or $output -notmatch $says) { ": $output" })" }
    }

    Test-Release "a full, passing run of this version and code" ""
    Test-Release "a changelog with a section for the version" "" -file "CHANGELOG.md" -from "## [Unreleased]" -to "## [1.0.0] - 2026-01-01"
    Test-Release "a tag that is no version" "not a version" -tag "v1.0.0"
    Test-Release "a tag with another version than ModHelperData.cs" "Version is 1\.0\.0 but the tag is 1\.0\.1" -tag "1.0.1" -receiptChange @{ modVersion = "1.0.1" }
    Test-Release "a changelog without notes" "no notes" -file "CHANGELOG.md" -from "- Frostbite" -to "Frostbite"
    Test-Release "a release without a receipt" "missing" -noReceipt
    Test-Release "a run with a failed test" "1 in-game test\(s\) failed: FrostbiteModGameTest" -receiptChange @{ failed = @("FrostbiteModGameTest") }
    Test-Release "a run with a skipped test" "1 in-game test\(s\) skipped" -receiptChange @{ skipped = @{ FrostbiteModGameTest = "no reason" } }
    Test-Release "a run of chosen tests" "a selected run" -receiptChange @{ suite = "selected" }
    Test-Release "a run without tests" "no in-game test passed" -receiptChange @{ passed = 0 }
    Test-Release "a run of another version" "ran on version 0\.9\.0" -receiptChange @{ modVersion = "0.9.0" }
    Test-Release "code changed after the run" "code changed" -file "Frostbite.cs" -from "20_000" -to "30_000"
}
finally {
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}

if ($problems.Count -gt 0) {
    Write-Host "$($problems.Count) problem(s) with the boss mod template"
    exit 1
}
Write-Host "The boss mod template is ready to be built and released on GitHub."
# Not the exit code of the last release check above, which was stopped on purpose: GitHub would take it for this script's
exit 0
