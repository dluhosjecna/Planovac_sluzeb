@echo off
:: Autor: Michael Dluhoš
:: Popis: Spustí sadu automatických testů aplikace PlanovacSluzeb
chcp 65001 > nul
dotnet run --project "%~dp0..\test\PlanovacSluzeb.Tests\PlanovacSluzeb.Tests.csproj" -c Release
