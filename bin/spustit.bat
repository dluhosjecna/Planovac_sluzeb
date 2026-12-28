@echo off
:: Autor: Michael Dluhoš
:: Popis: Spustí samostatnou okenní aplikaci PlanovacSluzeb bez potřeby IDE
chcp 65001 > nul
if not exist "%~dp0app\PlanovacSluzeb.exe" (
    call "%~dp0sestavit.bat"
    if errorlevel 1 exit /b 1
)
cd /d "%~dp0.."
start "" "%~dp0app\PlanovacSluzeb.exe" %*
