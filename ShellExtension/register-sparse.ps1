# Local test only (Developer Mode ON): register the sparse identity
# package against the Inno install folder so the Windows 11 modern
# context menu appears on this PC. Build the DLL first
# (build-shell.bat), install the app with Inno, then run this.
# A distributed sparse package must be signed with a trusted cert;
# this loose registration is for your own PC only.
param([string]$InstallDir = "$env:LOCALAPPDATA\Programs\YawStar\YawStar Folder Magician")
$ErrorActionPreference = "Stop"

$exe = Join-Path $InstallDir "YawStar Folder Magician.exe"
if (-not (Test-Path $exe)) { throw "App not found: $exe (install it with Inno Setup first)" }
$dll = Join-Path $PSScriptRoot "FolderMagicianShell.dll"
if (-not (Test-Path $dll)) { throw "Missing $dll (run build-shell.bat from an x64 VS prompt first)" }

Copy-Item $dll $InstallDir -Force
Copy-Item (Join-Path $PSScriptRoot "AppxManifest.xml") $InstallDir -Force
Copy-Item (Join-Path $PSScriptRoot "Assets") $InstallDir -Recurse -Force
Copy-Item (Join-Path $PSScriptRoot "MenuIcons") $InstallDir -Recurse -Force

Add-AppxPackage -Register (Join-Path $InstallDir "AppxManifest.xml") -ExternalLocation $InstallDir
Write-Host "Registered. Restart Explorer (or sign out/in) if the modern menu does not appear yet."
Write-Host "Undo: Get-AppxPackage YawStar.FolderMagician | Remove-AppxPackage"
