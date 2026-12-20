# Checks a release tag before players get it: the tag must be a version like 2.2.1, match the Version in
# ModHelperData.cs (Mod Helper uses that to tell players about updates), and CHANGELOG.md must describe it, either in
# its own section or in the Unreleased section the release workflow turns into one, and TestResults/ingame.json must
# show a passing in-game test run of this version and code. Works in Windows PowerShell 5.1 and PowerShell 7.
param(
    [Parameter(Mandatory = $true)] [string] $Tag,
    [string] $Root,
    [string[]] $Receipts = @("TestResults/ingame.json", "TestResults/ingame-testboss.json")
)

if (-not $Root) { $Root = Join-Path $PSScriptRoot "../.." }
$ErrorActionPreference = "Stop"
$errors = New-Object System.Collections.Generic.List[string]

function Report([string] $file, [string] $message) {
    $errors.Add("${file}: $message")
    Write-Host "::error file=$file::$message"
}

if ($Tag -notmatch '^\d+\.\d+\.\d+$') {
    Report "ModHelperData.cs" "tag '$Tag' is not a version like 2.2.1"
}

$data = [System.IO.File]::ReadAllText((Join-Path $Root "ModHelperData.cs"))
$match = [regex]::Match($data, 'const string Version = "([^"]+)"')
if (-not $match.Success) {
    Report "ModHelperData.cs" "no Version found"
} elseif ($match.Groups[1].Value -ne $Tag) {
    Report "ModHelperData.cs" "Version is $($match.Groups[1].Value) but the tag is $Tag; Mod Helper would show players the wrong version"
}

$changelog = [System.IO.File]::ReadAllText((Join-Path $Root "CHANGELOG.md"))
$ownSection = $changelog -match "(?m)^## \[$([regex]::Escape($Tag))\]"
$unreleased = [regex]::Match($changelog, '(?ms)^## \[Unreleased\]\s*$(.*?)(?=^## \[|\z)')
$hasUnreleased = $unreleased.Success -and ($unreleased.Groups[1].Value -match '(?m)^\s*-\s+\S')
if (-not $ownSection -and -not $hasUnreleased) {
    Report "CHANGELOG.md" "nothing under Unreleased and no section for $Tag, so the release would have no notes"
}

# A release can't promise more than it is: a "Since CBC 2.18.0" in the docs of the 2.17.0 release, or a boss in this repository
# (the test boss, the template) that asks for a newer CBC than the release, is a mistake that nothing else would notice (the
# test boss can't run on a CBC that says it is too old, and a boss mod that copies the template can't either)
if ($Tag -match '^\d+\.\d+\.\d+$') {
    $release = [version]$Tag
    $toldNewer = New-Object System.Collections.Generic.HashSet[string]
    $sources = @(Get-ChildItem -Path (Join-Path $Root "Api") -Recurse -Filter *.cs -File) +
        @(Get-ChildItem -Path (Join-Path $Root "docs") -Filter *.md -File) +
        @(Get-ChildItem -Path (Join-Path $Root "TestBoss"), (Join-Path $Root "templates") -Recurse -Filter *.cs -File -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -notmatch '[\/](bin|obj)[\/]' })
    foreach ($source in $sources) {
        $relative = $source.FullName.Substring((Resolve-Path $Root).Path.Length).TrimStart([char[]]@([char]92, [char]47)).Replace([string][char]92, '/')
        $text = [System.IO.File]::ReadAllText($source.FullName)
        foreach ($found in [regex]::Matches($text, 'Since CBC (\d+\.\d+\.\d+)|MinCbcVersion\s*=>\s*"(\d+\.\d+\.\d+)"')) {
            $said = if ($found.Groups[1].Success) { $found.Groups[1].Value } else { $found.Groups[2].Value }
            if ([version]$said -gt $release -and $toldNewer.Add("$relative/$said")) {
                Report $relative "says CBC $said, which is newer than the release ${Tag}: '$($found.Value)'"
            }
        }
    }
}

# The in-game tests can't run on GitHub, so a release needs their report: a passing run of every test, on this
# version and this code (TestRunReport.cs writes it, Get-SourceHash.ps1 says what "this code" is)
# Other mods in the repo have receipts of their own (the test boss's, #375); the first receipt is the mod's, whose version is
# the tag's.
$mainReceipt = $Receipts[0]
foreach ($reportFile in $Receipts) {
$reportPath = Join-Path $Root $reportFile
$rerun = "run the in-game tests on a Debug build and commit $reportFile with the version (see CONTRIBUTING.md)"
if (-not (Test-Path $reportPath)) {
    Report $reportFile "missing: $rerun"
} else {
    $report = [System.IO.File]::ReadAllText($reportPath) | ConvertFrom-Json
    $failed = @($report.failed)
    if ($failed.Count -gt 0) {
        Report $reportFile "$($failed.Count) in-game test(s) failed: $($failed -join ', ')"
    }
    # The quick suite (CBC_SUITE=quick) or chosen tests (CBC_TESTS) are for PRs; a release needs the full suite (#246).
    # Receipts from before the suite was recorded were full runs if nothing was skipped, which is checked below.
    if ($report.suite -and $report.suite -ne "full") {
        Report $reportFile "the in-game tests were a $($report.suite) run, not the full suite: run them without CBC_SUITE and CBC_TESTS and commit $reportFile with the version"
    }
    $skipped = @($report.skipped.PSObject.Properties | ForEach-Object { "$($_.Name) ($($_.Value))" })
    if ($skipped.Count -gt 0) {
        Report $reportFile "$($skipped.Count) in-game test(s) skipped, so this wasn't a full run: $($skipped -join ', ')"
    }
    # Tests that only run in runs of their own, like the crash test's two game starts, don't count either way
    $onRequest = @($report.onRequest.PSObject.Properties | ForEach-Object { $_.Name })
    if ($onRequest.Count -gt 0) {
        Write-Host "Not part of a normal run, run on their own when needed: $($onRequest -join ', ')"
    }
    if ($reportFile -eq $mainReceipt -and $report.modVersion -ne $Tag) {
        Report $reportFile "the in-game tests ran on version $($report.modVersion), not $Tag; $rerun"
    }
    $sourceHash = & (Join-Path $PSScriptRoot "Get-SourceHash.ps1") -Root $Root
    if ($report.sourceHash -ne $sourceHash) {
        Report $reportFile "the mod's code changed after the in-game tests ran (commit $($report.commit)); $rerun"
    }
}
}

# The README's pictures are made by hand before a release (tools/screenshots/Make-Screenshots.ps1, #269): only a
# reminder, since a release whose look didn't change can keep the old ones
$picturesFile = "TestResults/screenshots.json"
$picturesPath = Join-Path $Root $picturesFile
$pictures = if (Test-Path $picturesPath) { [System.IO.File]::ReadAllText($picturesPath) | ConvertFrom-Json } else { $null }
if (-not $pictures -or $pictures.modVersion -ne $Tag) {
    $made = if ($pictures) { "were last made for $($pictures.modVersion)" } else { "were never made by the script" }
    Write-Host "::warning file=${picturesFile}::The README's pictures $made, not ${Tag}: run tools/screenshots/Make-Screenshots.ps1, look through the changed ones and commit them with $picturesFile (see CONTRIBUTING.md)"
}

if ($errors.Count -gt 0) {
    Write-Host "$($errors.Count) release problem(s)"
    exit 1
}
Write-Host "Release $Tag matches ModHelperData.cs, CHANGELOG.md and a passing in-game test run of $($Receipts -join " and ") (game $($report.gameVersion))"
