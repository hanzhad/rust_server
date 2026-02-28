@echo off
:start

cd /d "%~dp0\rustds"

set "ARGS=-batchmode -nographics -logFile logs.txt"

for /f "usebackq tokens=* delims=" %%a in ("%~dp0server.cfg") do (
    set "line=%%a"
    if not "%%a"=="" call set "ARGS=%%ARGS%% +%%a"
)

echo Starting server with: %ARGS%
RustDedicated.exe %ARGS%

if %ERRORLEVEL% EQU 0 (
    echo Server stopped.
    pause
    exit
)

echo.
echo Server closed! Restart in 10 sec...
timeout /t 10
goto start
