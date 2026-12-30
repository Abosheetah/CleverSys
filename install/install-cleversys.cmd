@echo off
chcp 65001 >nul
title تنصيب كليفر — جهاز العميل
echo.
echo   تنصيب كليفر على جهاز العميل
echo   (هيطلب صلاحيات مدير تلقائيًا)
echo.
net session >nul 2>&1
if %errorlevel% neq 0 (
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install-cleversys.ps1" %*
echo.
pause
