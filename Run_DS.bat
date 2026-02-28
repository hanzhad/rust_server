@echo off
:start

cd /d "%~dp0\rustds"

:: Мы добавляем пароль прямо сюда, чтобы сервер не мог его проигнорировать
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
echo Сервер закрыт. Перезапуск через 10 секунд...
timeout /t 10
goto start