@echo off
REM Build Windows .exe with PyInstaller
py -m pip install -r requirements.txt
py -m PyInstaller --noconfirm --onefile --windowed --name Budget --icon app.ico app.py

echo.
echo Færdig! EXE findes i dist\Budget.exe
