@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo Opening http://127.0.0.1:8000/temperature.html
echo Press Ctrl+C to stop the HTTP server.
python -m http.server 8000 --bind 127.0.0.1
