@echo off
:start

cd /d "%~dp0\rustds"

RustDedicated.exe -batchmode -nographics ^
 +server.identity "build_server" ^
 +server.secure 0 ^
 +server.eac 0 ^
 +server.unofficial 1 ^
 +rcon.port 28016 ^
 +rcon.password "qwery123456789Q!Q" ^
 +rcon.web 1 ^
 -logFile "logs.txt"

echo.
echo Server closed! Restart in 10 sec...
timeout /t 10
goto start