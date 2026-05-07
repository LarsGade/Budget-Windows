@echo off
setlocal

REM Build standalone Budget.exe from C# WinForms project
set CONFIG=Release
set RUNTIME=win-x64
set OUTDIR=dist

echo Publishing %CONFIG% for %RUNTIME%...
dotnet publish Budget.csproj -c %CONFIG% -r %RUNTIME% --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true /p:EnableCompressionInSingleFile=true -o %OUTDIR%

if %ERRORLEVEL% neq 0 (
  echo.
  echo Build failed.
  exit /b %ERRORLEVEL%
)

echo.
echo Done. EXE: %OUTDIR%\Budget.exe
endlocal
