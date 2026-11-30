@echo off
setlocal EnableExtensions EnableDelayedExpansion
chcp 65001 >nul
title Qingyun Shijian
rem ===== Qingyun Shijian launcher =====
rem Opens the game in a standalone app window with a clean browser profile
rem (no extensions, no mouse-gesture add-ons). Needs only Edge or Chrome. No network/server required.

set "DIR=%~dp0"
if "%DIR:~-1%"=="\" set "DIR=%DIR:~0,-1%"
if not exist "%DIR%\index.html" (
  echo [ERROR] index.html not found next to this file. Please extract the whole zip first.
  pause
  exit /b 1
)
rem Non-ASCII paths (e.g. Chinese folder names) must be percent-encoded in the file URL: let PowerShell do it,
rem fall back to the 8.3 short path, and finally to a plain (space-escaped) URL.
set "QY_FILE=%DIR%\index.html"
set "URL="
for /f "usebackq delims=" %%U in (`powershell -NoProfile -ExecutionPolicy Bypass -Command "([System.Uri]$env:QY_FILE).AbsoluteUri" 2^>nul`) do set "URL=%%U"
if not defined URL (
  for %%S in ("%QY_FILE%") do set "SHORT=%%~sS"
  set "URL=file:///!SHORT:\=/!"
  set "URL=!URL: =%%20!"
)
set "PROFILE=%LOCALAPPDATA%\QingyunShijian\profile"
if not exist "%PROFILE%" mkdir "%PROFILE%" >nul 2>nul

set "BROWSER="
for %%P in (
  "%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe"
  "%ProgramFiles%\Microsoft\Edge\Application\msedge.exe"
  "%LocalAppData%\Microsoft\Edge\Application\msedge.exe"
  "%ProgramFiles%\Google\Chrome\Application\chrome.exe"
  "%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe"
  "%LocalAppData%\Google\Chrome\Application\chrome.exe"
) do if not defined BROWSER if exist %%P set "BROWSER=%%~P"

if not defined BROWSER (
  for %%K in (msedge.exe chrome.exe) do if not defined BROWSER (
    for /f "tokens=2,*" %%A in ('reg query "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\%%K" /ve 2^>nul ^| find "REG_SZ"') do if exist "%%B" set "BROWSER=%%B"
  )
)

if not defined BROWSER (
  echo Edge / Chrome not found. Opening with the default browser instead.
  echo Please disable mouse-gesture extensions for this page.
  start "" "%DIR%\index.html"
  exit /b 0
)

set "QY_COMMON=--user-data-dir="%PROFILE%" --disable-extensions --no-first-run --no-default-browser-check --autoplay-policy=no-user-gesture-required --disable-pinch --overscroll-history-navigation=0 --disable-pull-to-refresh-effect --disable-session-crashed-bubble --disable-infobars --disable-features=TranslateUI,msEdgeMouseGestures"
echo.
echo  TIP: pressing Shift 5 times opens the Windows "Sticky Keys" popup and the game loses focus.
echo       Turn it off once: Settings - Accessibility - Keyboard - Sticky keys - off "Keyboard shortcut for Sticky keys".
echo.
if defined QY_KIOSK (
  echo  Kiosk mode: press Alt+F4 to quit the game.
  echo "!BROWSER!" | find /i "msedge" >nul
  if not errorlevel 1 (
    start "" "!BROWSER!" --kiosk "!URL!" --edge-kiosk-type=fullscreen !QY_COMMON! !QY_DEBUG!
  ) else (
    start "" "!BROWSER!" --kiosk "!URL!" !QY_COMMON! !QY_DEBUG!
  )
  exit /b 0
)
start "" "!BROWSER!" --app="!URL!" !QY_COMMON! --window-size=1600,900 !QY_EXTRA! !QY_DEBUG!
exit /b 0
