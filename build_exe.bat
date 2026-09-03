@echo off
setlocal

REM Build standalone Budget.exe from C# WinForms project.
REM The script must be runnable from any working directory, so first move to the repo root.
cd /d "%~dp0"

set CONFIG=Release
set RUNTIME=win-x64
set OUTDIR=dist
set EXE=%OUTDIR%\Budget.exe
set ICON=ikon.ico

if not exist "%ICON%" (
  echo.
  echo Build failed: %ICON% was not found in the project root.
  echo Place %ICON% next to Budget.csproj and run this script again.
  exit /b 1
)

if exist "%OUTDIR%" rmdir /s /q "%OUTDIR%"

echo Publishing %CONFIG% for %RUNTIME%...
dotnet publish Budget.csproj -c %CONFIG% -r %RUNTIME% --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true /p:EnableCompressionInSingleFile=true /p:UseAppHost=true /p:AssemblyName=Budget /p:ApplicationIcon=%ICON% -o "%OUTDIR%"

if %ERRORLEVEL% neq 0 (
  echo.
  echo Build failed.
  exit /b %ERRORLEVEL%
)

if not exist "%EXE%" (
  echo.
  echo Build completed, but %EXE% was not created.
  echo Contents of %OUTDIR%:
  dir "%OUTDIR%"
  exit /b 1
)

echo.
echo Done. EXE: %EXE%
endlocal
