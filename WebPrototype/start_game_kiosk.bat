@echo off
chcp 65001 >nul
rem Kiosk fullscreen launcher: most browser shortcuts are disabled. Quit with Alt+F4.
set "QY_KIOSK=1"
call "%~dp0start_game.bat"
