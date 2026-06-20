@echo off
setlocal

REM Build standalone Budget.exe from C# WinForms project
set CONFIG=Release
set RUNTIME=win-x64
set OUTDIR=dist
set EXE=%OUTDIR%\Budget.exe

echo Publishing %CONFIG% for %RUNTIME%...
dotnet publish Budget.csproj -c %CONFIG% -r %RUNTIME% --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true /p:EnableCompressionInSingleFile=true /p:UseAppHost=true /p:AssemblyName=Budget -o %OUTDIR%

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
