@echo off
REM Build Windows .exe with PyInstaller
py -m pip install -r requirements.txt
py -m PyInstaller --noconfirm --onefile --windowed --name BudgetApp app.py

echo.
echo Færdig! EXE findes i dist\BudgetApp.exe
