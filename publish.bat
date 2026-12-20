@echo off
rem Release single-file exe -> publish\YawStar Folder Magician.exe  (~1.5 MB)
rem Framework-dependent (like Patch-01/02): the target PC needs the
rem .NET 10 Desktop Runtime (x86) installed once:
rem   https://dotnet.microsoft.com/download/dotnet/10.0
rem win-x86 because USkinDLL.dll (theme engine) is 32-bit only.
rem For a PC without the runtime, use publish-selfcontained.bat instead
rem (exe ~140 MB because it bundles the whole .NET runtime).
cd /d "%~dp0FolderMagician"
dotnet publish -c Release -r win-x86 --self-contained false ^
  -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false ^
  -o "%~dp0publish"
rem Original icon packs beside the exe, like the AutoIt build
if exist "%~dp0RES ICONS" xcopy /E /I /Y "%~dp0RES ICONS" "%~dp0publish\RES ICONS" >nul
echo.
echo Done: %~dp0publish\YawStar Folder Magician.exe
pause
