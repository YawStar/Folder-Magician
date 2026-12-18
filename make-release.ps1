# YawStar Folder Magician - make ReleaseInfo.json for a GitHub release.
#
# Usage (after publish.bat + compiling installer.iss with Inno Setup 6):
#   .\make-release.ps1 -Version 1.5.2.32 -SetupPath .\Output\YawStarFolderMagician_Setup.exe -Notes "What's new..."
#
# It refuses to run if the version does not match AppInfo.cs, the .csproj
# and installer.iss (a mismatch makes Check for Update loop forever), then
# writes ReleaseInfo.json next to this script with the Setup's SHA-256.
# Upload BOTH YawStarFolderMagician_Setup.exe and ReleaseInfo.json as
# assets of the GitHub release tagged v<Version> (e.g. v1.5.2.32).
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$SetupPath,
    [string]$Notes = ""
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

if (-not (Test-Path $SetupPath)) { throw "Setup file not found: $SetupPath" }

function Get-VersionFrom($path, $pattern) {
    $m = Select-String -Path $path -Pattern $pattern | Select-Object -First 1
    if (-not $m) { throw "Version not found in $path" }
    return $m.Matches[0].Groups[1].Value
}

$checks = @(
    @{ File = "$root\FolderMagician\AppInfo.cs";                 Found = Get-VersionFrom "$root\FolderMagician\AppInfo.cs" 'Version = "([\d.]+)"' },
    @{ File = "$root\FolderMagician\FolderMagician.csproj"; Found = Get-VersionFrom "$root\FolderMagician\FolderMagician.csproj" '<Version>([\d.]+)</Version>' },
    @{ File = "$root\installer.iss";                                    Found = Get-VersionFrom "$root\installer.iss" '#define MyAppVersion "([\d.]+)"' },
    @{ File = "$root\ShellExtension\AppxManifest.xml";                 Found = Get-VersionFrom "$root\ShellExtension\AppxManifest.xml" 'Identity[^>]*Version="([\d.]+)"' }
)
foreach ($c in $checks) {
    if ($c.Found -ne $Version) {
        throw "Version mismatch: $($c.File) says $($c.Found), but -Version is $Version. Bump it first, rebuild, then re-run."
    }
}

# The Setup must contain the Win11 shell DLL, or the app's
# Register Windows 11 Menu item ships broken. installer.iss skips it
# silently when missing, so refuse here instead: download the
# FolderMagicianShell artifact from GitHub Actions into
# ShellExtension\, recompile installer.iss, then re-run this script.
if (-not (Test-Path "$root\ShellExtension\FolderMagicianShell.dll")) {
    throw "ShellExtension\FolderMagicianShell.dll is missing, so the Setup was built without the Windows 11 menu DLL. Download it from GitHub Actions (Build Shell Extension), put it in ShellExtension\, recompile installer.iss, then re-run."
}

$hash = (Get-FileHash -Path $SetupPath -Algorithm SHA256).Hash.ToLowerInvariant()
$info = [ordered]@{
    version  = $Version
    setupUrl = "https://github.com/YawStar/Folder-Magician/releases/download/v$Version/YawStarFolderMagician_Setup.exe"
    sha256   = $hash
    notes    = $Notes
}
$json = $info | ConvertTo-Json
Set-Content -Path "$root\ReleaseInfo.json" -Value $json -Encoding UTF8

Write-Host "ReleaseInfo.json written for v$Version"
Write-Host "  sha256: $hash"
Write-Host "Upload to the GitHub release tagged v${Version}:"
Write-Host "  - YawStarFolderMagician_Setup.exe"
Write-Host "  - ReleaseInfo.json"
