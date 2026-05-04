@echo off
setlocal

set "PUBLISH_DIR=%~dp0dist\win-x64\publish"

REM Build Budget.exe (self-contained, single-file)
dotnet publish "%~dp0Budget.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:UseAppHost=true -o "%PUBLISH_DIR%"

if errorlevel 1 (
  echo.
  echo Build fejlede.
  exit /b 1
)

if not exist "%PUBLISH_DIR%\Budget.exe" (
  echo.
  echo Build blev gennemfoert, men Budget.exe blev ikke fundet.
  echo Tjek outputmappe: "%PUBLISH_DIR%"
  exit /b 1
)

echo.
echo Build færdig.
echo EXE findes her:
echo "%PUBLISH_DIR%\Budget.exe"
endlocal
