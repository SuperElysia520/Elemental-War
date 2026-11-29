@echo off
setlocal
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Requesting Administrator privileges to install FPS AccountService...
    powershell.exe -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)
set "SCRIPT_PATH=%~dp0Deployment\Install-PinnedRainyunBackend.ps1"
if not exist "%SCRIPT_PATH%" set "SCRIPT_PATH=%~dp0Install-PinnedRainyunBackend.ps1"
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%SCRIPT_PATH%" %*
echo.
pause
endlocal
