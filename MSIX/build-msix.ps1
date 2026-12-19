# Build the full Microsoft Store MSIX (unsigned; the Store signs it).
#
# Before running:
#   1. publish-selfcontained.bat
#                             -> publish-selfcontained\...exe + RES ICONS
#      (NOT publish.bat: that exe is framework-dependent, so on a Store
#      user's PC without the .NET 8 Desktop Runtime (x86) it will not
#      start at all. The Store package must carry its own runtime.
#      GitHub/Inno keeps the small framework-dependent exe.)
#   2. ShellExtension\build-shell.bat (x64 VS prompt)
#                             -> ShellExtension\FolderMagicianShell.dll
#   3. Reserve the app name in Partner Center and copy the exact
#      Identity Name + Publisher from App management > App identity.
#
# Example:
#   .\MSIX\build-msix.ps1 -IdentityName "12345YawHackka.YawStarFolderMagician" `
#       -Publisher "CN=xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx" -Version 1.5.2.32
#
# -Version is the APP version (1.5.2.32). The Store reserves the 4th
# part of the PACKAGE version, so it must be 0; this script maps
# 1.5.2.32 -> package 1.5.32.0 automatically (revision moves to build,
# so 1.5.2.33 -> 1.5.33.0 still sorts as an update).
#
# Output: MSIX\YawStarFolderMagician_<PackageVersion>_x64.msix
# Upload that file in Partner Center (Packages step). For a local
# sideload test only, sign it with a self-signed cert whose subject
# equals -Publisher and trust that cert first; never ship that build.
param(
    [Parameter(Mandatory = $true)][string]$IdentityName,
    [Parameter(Mandatory = $true)][string]$Publisher,
    [string]$Version = "1.5.2.32"
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$stage = Join-Path $root "msix-stage"

$exe = Join-Path $root "publish-selfcontained\YawStar Folder Magician.exe"
$dll = Join-Path $root "ShellExtension\FolderMagicianShell.dll"
foreach ($f in @($exe, $dll)) {
    if (-not (Test-Path $f)) { throw "Missing: $f  (see steps at top of this script)" }
}

$makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" `
    -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1
if (-not $makeappx) { throw "makeappx.exe not found - install the Windows 10/11 SDK." }

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory $stage | Out-Null
Copy-Item $exe $stage
Copy-Item $dll $stage
Copy-Item (Join-Path $root "publish-selfcontained\RES ICONS") $stage -Recurse
Copy-Item (Join-Path $PSScriptRoot "Assets") $stage -Recurse
Copy-Item (Join-Path $root "ShellExtension\MenuIcons") $stage -Recurse

# Store package version: 4th part is reserved by the Store and must
# be 0. App 1.5.2.32 -> package 1.5.2.32; app 1.5.2.32 -> 1.5.32.0.
$parts = $Version.Split(".")
if ($parts.Count -ne 4) { throw "-Version must be the 4-part app version, e.g. 1.5.2.32" }
$pkgVersion = if ($parts[3] -eq "0") { "$($parts[0]).$($parts[1]).$($parts[2]).0" } else { "$($parts[0]).$($parts[1]).$($parts[3]).0" }
Write-Host "App version $Version -> Store package version $pkgVersion"

$manifest = Get-Content (Join-Path $PSScriptRoot "Package.appxmanifest") -Raw
$manifest = $manifest.Replace("__IDENTITY_NAME__", $IdentityName) `
                      .Replace("__PUBLISHER__", $Publisher) `
                      .Replace("__VERSION__", $pkgVersion)
Set-Content (Join-Path $stage "AppxManifest.xml") $manifest -Encoding UTF8

$out = Join-Path $PSScriptRoot "YawStarFolderMagician_${pkgVersion}_x64.msix"
& $makeappx.FullName pack /d $stage /p $out /o
if ($LASTEXITCODE -ne 0) { throw "makeappx failed ($LASTEXITCODE)" }
Write-Host "Done: $out"
Write-Host "Upload this .msix in Partner Center. Inno Setup is still used for GitHub/WinGet."
