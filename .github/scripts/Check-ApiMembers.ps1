# Keeps Api/Members.txt, the list of everything in the boss API and the release each member came with, true to a build:
# - a member that is gone breaks the boss mods built against it, so it is an error (the API version has to go up for that);
# - a new member has to say "Since CBC x.y.z" in its documentation, and to be on the list.
# CBC reads the list itself (Api/ApiUse.cs) to tell the author of a boss mod when its MinCbcVersion is older than something
# the boss uses, which players with that older version would find out as a crash.
#
#   pwsh .github/scripts/Check-ApiMembers.ps1            # what build.yml runs, on the Release build
#   pwsh .github/scripts/Check-ApiMembers.ps1 -Update    # writes the list; look at the diff before it is committed
#
# Works in Windows PowerShell 5.1 and PowerShell 7, on Windows and Linux.
param(
    # The built DLL, with its documentation next to it; the newest of the Release and Debug builds without
    [string] $Dll = "",
    [switch] $Update
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$list = Join-Path $root "Api/Members.txt"
if (-not $Dll) {
    $built = @(Get-ChildItem (Join-Path $root "obj/*/CustomBossChallenge.dll") | Sort-Object LastWriteTime -Descending)
    if (-not $built) { throw "Build the mod first: there is no obj/*/CustomBossChallenge.dll" }
    $Dll = $built[0].FullName
}
$xml = [System.IO.Path]::ChangeExtension((Resolve-Path $Dll).Path, ".xml")
if (-not (Test-Path $xml)) { throw "There is no documentation next to the DLL: $xml" }

# A Debug build's documentation has the mod's insides too: the same filter as a Release build's, on a copy
$work = Join-Path ([System.IO.Path]::GetTempPath()) "cbc-members-$([System.IO.Path]::GetRandomFileName()).xml"
Copy-Item $xml $work
try {
    & dotnet fsi (Join-Path $root "tools/Filter-ApiDocs.fsx") $Dll $work | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "tools/Filter-ApiDocs.fsx failed" }
    [xml] $docs = [System.IO.File]::ReadAllText($work)
}
finally { Remove-Item $work -ErrorAction SilentlyContinue }

$first = "2.18.0"
$now = @{}
$types = @{}
foreach ($member in $docs.doc.members.member) {
    $since = [regex]::Match($member.InnerText, 'Since\s+CBC\s+(\d+\.\d+\.\d+)', 'IgnoreCase')
    $now[$member.name] = if ($since.Success) { $since.Groups[1].Value } else { "" }
    if ($member.name.StartsWith("T:")) { $types[$member.name.Substring(2)] = $now[$member.name] }
}
# A member that says nothing came with its type
foreach ($name in @($now.Keys)) {
    if ($now[$name]) { continue }
    $of = $name.Substring(2) -replace '\(.*$', ''
    while ($of.Contains(".")) {
        $of = $of.Substring(0, $of.LastIndexOf("."))
        if ($types[$of]) { $now[$name] = $types[$of]; break }
    }
}

$known = @{}
if (Test-Path $list) {
    foreach ($line in [System.IO.File]::ReadAllLines($list)) {
        if (-not $line -or $line.StartsWith("#")) { continue }
        $version, $name = $line.Split(" ", 2)
        $known[$name] = $version
    }
}

$problems = @()
foreach ($name in $known.Keys) {
    if (-not $now.ContainsKey($name)) { $problems += "$name is gone, or has no documentation: boss mods built against it break" }
}
foreach ($name in @($now.Keys)) {
    if ($known.ContainsKey($name)) {
        if (-not $now[$name]) { $now[$name] = $known[$name] }
        elseif ($known[$name] -ne $now[$name]) { $problems += "$name came with $($known[$name]) in Api/Members.txt, and says since CBC $($now[$name])" }
    }
    elseif (-not $now[$name] -and $known.Count) { $problems += "$name is new: its documentation has to say `"Since CBC x.y.z.`", the release it comes with" }
    else {
        if (-not $now[$name]) { $now[$name] = $first }
        if (-not $Update) { $problems += "$name is new: run .github/scripts/Check-ApiMembers.ps1 -Update" }
    }
}

if ($Update) {
    $lines = @("# Everything in the boss API, with the release it came with ($first for what is older). Written by .github/scripts/Check-ApiMembers.ps1 -Update.")
    $names = [string[]] @($now.Keys | Where-Object { $now[$_] })
    [Array]::Sort($names, [System.StringComparer]::Ordinal)
    foreach ($name in $names) { $lines += "$($now[$name]) $name" }
    [System.IO.File]::WriteAllText($list, (($lines -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding($false)))
    Write-Host "Wrote $($names.Count) members to Api/Members.txt"
}

foreach ($problem in ($problems | Sort-Object)) { Write-Host "::error::$problem" }
if ($problems) { exit 1 }
Write-Host "Api/Members.txt has every one of the $($now.Count) members of the API"
