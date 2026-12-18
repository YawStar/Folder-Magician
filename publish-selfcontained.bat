@echo off
rem OPTIONAL: self-contained single-file exe (~140 MB).
rem Bundles the whole .NET runtime, so the target PC needs nothing installed.
rem For normal use publish.bat gives a ~1.5 MB exe instead.
cd /d "%~dp0FolderMagician"
dotnet publish -c Release -r win-x86 --self-contained true ^
  -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -p:IncludeNativeLibrariesForSelfExtract=true ^
  -o "%~dp0publish-selfcontained"
rem Original icon packs beside the exe, like publish.bat
if exist "%~dp0RES ICONS" xcopy /E /I /Y "%~dp0RES ICONS" "%~dp0publish-selfcontained\RES ICONS" >nul
echo.
echo Done: %~dp0publish-selfcontained\YawStar Folder Magician.exe
pause
