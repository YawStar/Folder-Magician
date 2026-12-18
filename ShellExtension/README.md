# Windows 11 Modern Context Menu (IExplorerCommand)

Registry shell verbs only appear under "Show more options".
The modern menu requires a packaged app (MSIX identity) + an
IExplorerCommand COM server - this is how NanaZip does it
(NanaZip is distributed as a signed MSIX package).

## Pieces in this folder
- `FolderMagicianShell.cpp` - native x64 COM DLL implementing
  IExplorerCommand with a submenu (13 colours, Restore Default,
  Open with YS Folder Magician). Each item launches
  `YawStar Folder Magician.exe --change-icon / --restore-default /
  --select-folder` from the install folder.
- `AppxManifest.xml` - **sparse** (external-location) identity manifest
  for the Inno build, declaring `windows.fileExplorerContextMenus`
  for `Directory` and `Directory\Background`, with
  `uap10:AllowExternalContent` (required for sparse packages).
- `Assets/` - StoreLogo / Square150 / Square44 / Wide310 logos
  generated from the main icon (the manifest references them).
- `build-shell.bat` - build the DLL (x64 VS prompt).
- `register-sparse.ps1` - dev-mode loose registration for local
  testing against the Inno install folder (copies DLL + manifest +
  Assets there first).

## Distribution
- Microsoft Store: use `..\MSIX\` (full package, binaries inside,
  Store signs it) - see `..\MSIX\README.md`. Inno Setup is still
  needed for GitHub Releases + WinGet; the two are separate channels.
- GitHub/Inno: a sparse package must be code-signed with a trusted
  certificate; self-signed packages require the user to trust the
  certificate first, so this is not enabled by default.
  The classic registry menu remains for the Inno build.
