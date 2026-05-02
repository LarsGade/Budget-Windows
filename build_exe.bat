@echo off
REM Build Windows .exe with PyInstaller
set ICON_FILE=app.ico
py -m pip install -r requirements.txt
py -m PyInstaller --noconfirm --onefile --windowed --name Budget --icon %ICON_FILE% app.py

echo.
echo Færdig! EXE findes i dist\Budget.exe
