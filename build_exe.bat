@echo off
setlocal

where dotnet >nul 2>nul
if errorlevel 1 (
  echo [FEJL] .NET SDK blev ikke fundet. Installer .NET 8 SDK: https://dotnet.microsoft.com/download
  exit /b 1
)

echo Bygger Budget.exe (self-contained, single-file)...
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
if errorlevel 1 (
  echo [FEJL] Build fejlede.
  exit /b 1
)

echo.
echo Færdig!
echo EXE: bin\Release\net8.0-windows\win-x64\publish\Budget.exe
endlocal
