@echo off
setlocal

set "SCRIPT_DIR=%~dp0"
set "PROJECT_FILE=%SCRIPT_DIR%ExplorerBridge\ExplorerBridge.csproj"
set "RUN_OUTPUT=%SCRIPT_DIR%artifacts\run"
set "APP_EXE=%RUN_OUTPUT%\ExplorerBridge.exe"

cd /d "%SCRIPT_DIR%"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo ExplorerBridge needs the .NET SDK or runtime on PATH.
    echo Install .NET 8 Desktop Runtime or a newer .NET SDK, then try again.
    pause
    exit /b 1
)

echo Closing existing ExplorerBridge instances...
powershell -NoProfile -ExecutionPolicy Bypass -Command "Get-Process ExplorerBridge -ErrorAction SilentlyContinue | Stop-Process -Force"

echo Building ExplorerBridge...
dotnet build "%PROJECT_FILE%" --configuration Release --nologo --output "%RUN_OUTPUT%"
set "EXIT_CODE=%ERRORLEVEL%"

if not "%EXIT_CODE%"=="0" (
    echo.
    echo ExplorerBridge build failed. Exit code: %EXIT_CODE%
    pause
    exit /b %EXIT_CODE%
)

if not exist "%APP_EXE%" (
    echo ExplorerBridge executable was not found:
    echo "%APP_EXE%"
    pause
    exit /b 1
)

echo Starting ExplorerBridge...
start "ExplorerBridge" "%APP_EXE%"

exit /b 0
