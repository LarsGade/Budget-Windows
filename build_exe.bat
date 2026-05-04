@echo off
setlocal

REM Build Budget.exe (self-contained, single-file)
dotnet publish Budget.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

if errorlevel 1 (
  echo.
  echo Build fejlede.
  exit /b 1
)

echo.
echo Build færdig.
echo EXE findes her:
echo bin\Release\net8.0-windows\win-x64\publish\Budget.exe
endlocal
