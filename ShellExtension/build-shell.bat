@echo off
rem Build the x64 IExplorerCommand DLL for the Windows 11 modern menu.
rem Run from an "x64 Native Tools Command Prompt for VS" (cl.exe on PATH).
rem Output: FolderMagicianShell.dll beside this file.
cd /d "%~dp0"
where cl >nul 2>nul || (
  echo cl.exe not found. Open "x64 Native Tools Command Prompt for VS" and run again.
  pause & exit /b 1
)
cl /LD /EHsc /O2 /MT FolderMagicianShell.cpp /link /DEF:FolderMagicianShell.def ole32.lib shell32.lib shlwapi.lib
if errorlevel 1 ( echo Build failed. & pause & exit /b 1 )
echo.
echo Done: %~dp0FolderMagicianShell.dll
pause
