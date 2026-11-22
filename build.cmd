@echo off
setlocal
cd /d "%~dp0"
dotnet publish FolderIcon.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist
if errorlevel 1 exit /b 1
echo.
echo Ready: dist
pause
