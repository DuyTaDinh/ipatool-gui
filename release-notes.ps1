# Writes the text of a GitHub release to .\dist\release-notes.md:
# docs/releases/<version>.md (what's new, written by hand) + docs/release-notes.md (the same for every release).
#   ./release-notes.ps1                 -> the newest version in CHANGELOG.md
#   ./release-notes.ps1 -Version 1.2.0  -> that version (used by CI for tags)
param([string]$Version = "")

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
if (-not $Version) {
    if ((Get-Content -Raw -Encoding utf8 "$root\CHANGELOG.md") -notmatch '(?m)^## \[(\d[^\]]*)\]') { throw "CHANGELOG.md has no released version" }
    $Version = $Matches[1]
}
$highlights = "$root\docs\releases\$Version.md"
if (-not (Test-Path $highlights)) { throw "docs/releases/$Version.md is missing: write what's new in $Version for users" }

$common = (Get-Content -Raw -Encoding utf8 "$root\docs\release-notes.md").Replace('{version}', $Version)
$text = (Get-Content -Raw -Encoding utf8 $highlights).TrimEnd() + "`n`n" + $common
New-Item -ItemType Directory -Force "$root\dist" | Out-Null
[IO.File]::WriteAllText("$root\dist\release-notes.md", ($text -replace "`r`n", "`n"))
Write-Host "Done: $root\dist\release-notes.md ($Version)"
