@echo off
chcp 65001 >nul
rem Fullscreen launcher (press F11 to leave fullscreen)
set "QY_EXTRA=--start-fullscreen"
call "%~dp0start_game.bat"
