@echo off
rem Build and run (requires .NET 10 SDK: https://dotnet.microsoft.com/download)
rem win-x86 because USkinDLL.dll (theme engine) is 32-bit only.
cd /d "%~dp0FolderMagician"
dotnet run -c Debug -r win-x86
pause
