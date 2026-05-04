@echo off
setlocal

set "ROOT_DIR=%~dp0"
set "PUBLISH_DIR=%ROOT_DIR%dist\win-x64\publish"
set "LOG_DIR=%ROOT_DIR%dist\logs"
set "LOG_FILE=%LOG_DIR%\publish.log"

where dotnet >nul 2>&1
if errorlevel 1 (
  echo.
  echo Fejl: .NET SDK blev ikke fundet. Installer .NET 8 SDK og proev igen.
  exit /b 1
)

cd /d "%ROOT_DIR%"

if exist "%PUBLISH_DIR%" rmdir /s /q "%PUBLISH_DIR%"
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%"

echo.
echo Restorerer NuGet pakker...
dotnet restore "%ROOT_DIR%Budget.csproj"
if errorlevel 1 (
  echo.
  echo Restore fejlede.
  exit /b 1
)

REM Build Budget.exe (self-contained, single-file)
echo.
echo Bygger Budget.exe (single-file)...
dotnet publish "%ROOT_DIR%Budget.csproj" -f net8.0-windows -c Release -r win-x64 --self-contained true --no-restore -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:UseAppHost=true -p:EnableWindowsTargeting=true -o "%PUBLISH_DIR%" > "%LOG_FILE%" 2>&1

if errorlevel 1 (
  echo.
  echo Single-file publish fejlede. Proever fallback publish...
  dotnet publish "%ROOT_DIR%Budget.csproj" -f net8.0-windows -c Release -r win-x64 --self-contained true --no-restore -p:PublishSingleFile=false -p:UseAppHost=true -p:EnableWindowsTargeting=true -o "%PUBLISH_DIR%" >> "%LOG_FILE%" 2>&1
  if errorlevel 1 (
    echo.
    echo Build fejlede.
    echo Se log: "%LOG_FILE%"
    exit /b 1
  )
)

if not exist "%PUBLISH_DIR%\Budget.exe" (
  echo.
  for /f "delims=" %%F in ('dir /b /s "%PUBLISH_DIR%\*.exe" 2^>nul') do (
    copy /y "%%F" "%PUBLISH_DIR%\Budget.exe" >nul
    goto :found_exe
  )
  echo Build blev gennemfoert, men ingen .exe blev fundet.
  echo Se log: "%LOG_FILE%"
  exit /b 1
)
:found_exe

echo.
echo Build færdig.
echo EXE findes her:
echo "%PUBLISH_DIR%\Budget.exe"
echo.
dir /b "%PUBLISH_DIR%"
endlocal
