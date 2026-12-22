# Prints a SHA-256 of the mod's own source: every file that ends up in the DLL or the Thunderstore package, and the
# ones that decide how it is built. The in-game tests count too, since they are built into the DLL; docs, the website,
# CI and the unit and property tests don't. The test boss (TestBoss/, #369) counts,
# on purpose: it is not part of the DLL, but the boss API's in-game tests run against it, so a change to it has to make them
# run again (its .cs and .csproj files match the rules below, and nothing skips the folder). CHANGELOG.md and LICENSE are left out, also
# when the csproj embeds them, as CBC does with CHANGELOG.md for What's new (#264): the release rotates
# CHANGELOG.md after the tests ran, and neither changes what the mod does; the unit tests read CHANGELOG.md on every push.
# Debug builds embed the hash (CustomBossChallenge.csproj), the in-game tests write it to TestResults/ingame.json and
# Check-Release.ps1 compares it with the tagged code, so a release is refused when the code changed after the tests ran.
# Text files count with LF line endings, so a Windows checkout and CI's Linux checkout agree. Works in Windows
# PowerShell 5.1 and PowerShell 7.
param(
    [string] $Root
)

if (-not $Root) { $Root = Join-Path $PSScriptRoot "../.." }
$ErrorActionPreference = "Stop"
$Root = (Resolve-Path $Root).Path.TrimEnd('\', '/')

# Never looked into: build output and tools anywhere, and the folders at the top that aren't the mod
$skipAnywhere = @("bin", "obj", ".git", ".vs", ".idea", "node_modules")
$skipAtTop = @("UnitTests", "PropertyTests", "web", "UnityProject", "docs", "tools", "templates", ".github", ".claude")

# Every file the csproj builds into the DLL by name, like the CHIMPS round sets in Config/RoundSets (#169), so a new
# embedded file counts without a rule of its own. Wildcards (the website's data, only in Debug builds) are left to the
# rules below.
$embedded = @{}
# A boss mod's repository (#375) has a project of its own; the hash is made the same way
$projectFile = Join-Path $Root "CustomBossChallenge.csproj"
if (-not (Test-Path $projectFile)) { $projectFile = @(Get-ChildItem -Path $Root -Filter *.csproj -File)[0].FullName }
[xml] $project = Get-Content -Raw $projectFile
foreach ($item in $project.SelectNodes("//*[local-name()='EmbeddedResource'][@Include]")) {
    foreach ($include in $item.Include.Split(';')) {
        $path = $include.Trim().Replace('\', '/')
        if ($path -and -not $path.Contains('*')) { $embedded[$path] = $true }
    }
}

function Test-Counts([string] $relative) {
    # Before the embedded files, or CHANGELOG.md would count as one of them
    if (@("CHANGELOG.md", "LICENSE") -contains $relative) { return $false }
    if ($embedded.ContainsKey($relative)) { return $true }
    $extension = [System.IO.Path]::GetExtension($relative).ToLowerInvariant()
    switch ($extension) {
        ".cs" { return $true }
        ".csproj" { return $true }
        # Config/ holds data built into the DLL too, such as the CHIMPS round sets (#169)
        ".json" { return $relative.StartsWith("Localization/") -or $relative.StartsWith("Config/") -or $relative -eq "global.json" }
        ".bundle" { return $relative.StartsWith("Bundles/") }
        # Built in by btd6.targets (Icon.png among them) or packed by thunderstore.toml
        ".png" { return -not [System.IO.Path]::GetFileName($relative).StartsWith("Screenshot") }
    }
    return @("README.md", "thunderstore.toml") -contains $relative
}

$files = New-Object System.Collections.Generic.List[string]
function Add-Folder([string] $folder, [string] $prefix) {
    foreach ($directory in [System.IO.Directory]::GetDirectories($folder)) {
        $name = [System.IO.Path]::GetFileName($directory)
        if ($skipAnywhere -contains $name) { continue }
        if ($prefix -eq "" -and $skipAtTop -contains $name) { continue }
        Add-Folder $directory "$prefix$name/"
    }
    foreach ($file in [System.IO.Directory]::GetFiles($folder)) {
        $relative = $prefix + [System.IO.Path]::GetFileName($file)
        if (Test-Counts $relative) { $files.Add($relative) }
    }
}
Add-Folder $Root ""
$files.Sort([System.StringComparer]::Ordinal)

$sha = [System.Security.Cryptography.SHA256]::Create()
function Get-Hex([byte[]] $bytes) {
    return -join ($sha.ComputeHash($bytes) | ForEach-Object { $_.ToString("x2") })
}

$lines = New-Object System.Text.StringBuilder
foreach ($relative in $files) {
    $bytes = [System.IO.File]::ReadAllBytes((Join-Path $Root $relative))
    if (-not ($relative.EndsWith(".bundle") -or $relative.EndsWith(".png"))) {
        # CRLF -> LF, the way git stores the file
        $kept = New-Object System.Collections.Generic.List[byte] $bytes.Length
        for ($i = 0; $i -lt $bytes.Length; $i++) {
            if ($bytes[$i] -eq 13 -and $i + 1 -lt $bytes.Length -and $bytes[$i + 1] -eq 10) { continue }
            $kept.Add($bytes[$i])
        }
        $bytes = $kept.ToArray()
    }
    [void] $lines.Append("$(Get-Hex $bytes)  $relative`n")
}

Write-Output (Get-Hex ([System.Text.Encoding]::UTF8.GetBytes($lines.ToString())))
