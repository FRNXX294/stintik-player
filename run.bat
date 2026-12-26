@echo off
chcp 65001 >nul
set "ROOT=%~dp0"
if exist "%ROOT%dist\StintikPlayer.exe" (
    start "" "%ROOT%dist\StintikPlayer.exe"
) else (
    cd /d "%ROOT%"
    dotnet run -c Release
)
