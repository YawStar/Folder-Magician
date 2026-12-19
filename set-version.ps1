# YawStar Folder Magician - set the app version everywhere in one go.
#
# Usage:
#   .\set-version.ps1 -Version 0.0.0.1     # old build, for update testing
#   .\set-version.ps1 -Version 1.5.2.32    # test full release
#   .\set-version.ps1 -Version 1.5.2.32     # back to the real release version
#
# Updates AppInfo.cs, FolderMagician.csproj, app.manifest, installer.iss,
# ShellExtension\AppxManifest.xml, MSIX\build-msix.ps1 and the sample
# ReleaseInfo.json, so they can never disagree (make-release.ps1 refuses
# to run when they do). README.md and PATCH_HISTORY.md are history and
# are deliberately left alone.
param(
    [Parameter(Mandatory = $true)][string]$Version
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

if ($Version -notmatch '^\d+\.\d+\.\d+\.\d+$') {
    throw "Version must be 4 parts, e.g. 1.5.2.32 (got: $Version)"
}
foreach ($part in $Version.Split('.')) {
    if ([int]$part -gt 65535) { throw "Each version part must be 0-65535 (got: $Version)" }
}

# File, regex (group 1 = text before the version, group 2 = text after it)
$edits = @(
    @{ File = "FolderMagician\AppInfo.cs";            Pattern = '(Version = ")\d+\.\d+\.\d+\.\d+(")' },
    @{ File = "FolderMagician\FolderMagician.csproj"; Pattern = '(<Version>)\d+\.\d+\.\d+\.\d+(</Version>)' },
    @{ File = "FolderMagician\FolderMagician.csproj"; Pattern = '(<AssemblyVersion>)\d+\.\d+\.\d+\.\d+(</AssemblyVersion>)' },
    @{ File = "FolderMagician\FolderMagician.csproj"; Pattern = '(<FileVersion>)\d+\.\d+\.\d+\.\d+(</FileVersion>)' },
    @{ File = "FolderMagician\app.manifest";          Pattern = '(assemblyIdentity version=")\d+\.\d+\.\d+\.\d+(")' },
    @{ File = "installer.iss";                        Pattern = '(#define MyAppVersion ")\d+\.\d+\.\d+\.\d+(")' },
    @{ File = "ShellExtension\AppxManifest.xml";      Pattern = '(<Identity[^>]*Version=")\d+\.\d+\.\d+\.\d+(")' },
    @{ File = "MSIX\build-msix.ps1";                  Pattern = '(\[string\]\$Version = ")\d+\.\d+\.\d+\.\d+(")' },
    @{ File = "ReleaseInfo.json";                     Pattern = '("version": ")\d+\.\d+\.\d+\.\d+(")' },
    @{ File = "ReleaseInfo.json";                     Pattern = '(releases/download/v)\d+\.\d+\.\d+\.\d+(/)' }
)

# Check everything first, so a surprise in one file cannot leave the
# version half-changed across the others.
foreach ($edit in $edits) {
    $path = Join-Path $root $edit.File
    $count = ([regex]::Matches((Get-Content -Path $path -Raw), $edit.Pattern)).Count
    if ($count -ne 1) {
        throw "Expected exactly 1 match in $($edit.File) for pattern $($edit.Pattern), found $count. Nothing was changed; check that file by hand."
    }
}

foreach ($edit in $edits) {
    $path = Join-Path $root $edit.File
    $text = Get-Content -Path $path -Raw
    $newText = $text -replace $edit.Pattern, ('${1}' + $Version + '${2}')
    if ($newText -ne $text) {
        # Write UTF-8 without BOM (Windows PowerShell 5.1 Set-Content adds one)
        [System.IO.File]::WriteAllText($path, $newText, (New-Object System.Text.UTF8Encoding($false)))
    }
    Write-Host "  $($edit.File)"
}

Write-Host "Version set to $Version everywhere."
Write-Host "Next: publish.bat, compile installer.iss, then make-release.ps1 -Version $Version ..."
