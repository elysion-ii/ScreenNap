# ScreenNap release notes: the CHANGELOG.md section of one version
#
# The installer build gates on this section (build/Installer.ps1) and the release workflow
# publishes it as the GitHub Release notes (.github/workflows/release.yml), so both read
# the heading the same way: "## [X.Y.Z]", the version in brackets. A version without that
# heading fails here, before the release tag is of any use.
#
# Usage: ReleaseNotes.ps1 -Version 1.8.0 [-OutFile release-notes.md]
# Exits 1 when CHANGELOG.md or the version's section is missing.

param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$OutFile
)

$SolutionDir = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$ChangelogPath = Join-Path $SolutionDir "CHANGELOG.md"
if (-not (Test-Path $ChangelogPath)) {
    Write-Host "   [ERROR] CHANGELOG.md not found at $ChangelogPath" -ForegroundColor Red
    exit 1
}

# The section runs from its heading to the next "## " heading or the end of the file
$Heading = '^## \[' + [regex]::Escape($Version) + '\].*?$'
$Pattern = '(?ms)' + $Heading + '(.*?)(?=^## |\z)'
$Found = [regex]::Match((Get-Content $ChangelogPath -Raw), $Pattern)
if (-not $Found.Success) {
    Write-Host "   [ERROR] CHANGELOG.md has no '## [$Version]' section" -ForegroundColor Red
    Write-Host "   Add it before building the installer or tagging the release" -ForegroundColor Yellow
    exit 1
}

$Notes = $Found.Groups[1].Value.Trim()
if ($OutFile) {
    $Notes | Set-Content -Path $OutFile -Encoding utf8
}
$Notes
# The caller reads $LASTEXITCODE, which a script sets only through exit
exit 0
