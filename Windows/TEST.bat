@echo off
chcp 65001 >nul
title PatchCheck - Testler
cd /d "%~dp0Testler"
rem ROM ve recovery dosyalarinin durdugu klasoru bu dosyanin ustune birakirsan
rem gercek-ornekler.json'daki gercek dosyalar da sinanir.
if "%~1"=="" (
    dotnet run -c Release
) else (
    dotnet run -c Release -- "%~1"
)
pause
