@echo off
:: Autor: Michael Dluhoš
:: Popis: Přeloží aplikaci PlanovacSluzeb do samostatně spustitelné podoby v bin\app\
chcp 65001 > nul
echo Sestavuji aplikaci PlanovacSluzeb...
dotnet build "%~dp0..\src\PlanovacSluzeb\PlanovacSluzeb.csproj" -c Release -o "%~dp0app"
if errorlevel 1 (
    echo CHYBA pri sestavovani!
    pause
    exit /b 1
)
echo Hotovo! Spustitelny soubor je v: %~dp0app\PlanovacSluzeb.exe
