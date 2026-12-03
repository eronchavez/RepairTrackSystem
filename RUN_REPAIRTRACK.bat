@echo off
setlocal
cd /d "%~dp0"

echo Building RepairTrack...
dotnet build "%~dp0RepairTrack.sln" --nologo
if errorlevel 1 (
    echo.
    echo Build failed. RepairTrack was not launched.
    pause
    exit /b 1
)

if not exist "%~dp0bin\Debug\net9.0-windows\RepairTrack.exe" (
    echo.
    echo Build succeeded, but RepairTrack.exe was not found.
    pause
    exit /b 1
)

echo Starting RepairTrack...
start "" "%~dp0bin\Debug\net9.0-windows\RepairTrack.exe"
endlocal