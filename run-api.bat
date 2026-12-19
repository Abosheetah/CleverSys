@echo off
chcp 65001 >nul
cd /d "%~dp0"

echo.
echo   CleverSys API - خدمة الموبايل على جهاز المحل
echo   المنفذ: 5080   (شغّلها من نفس الجهاز اللي عليه قاعدة البيانات)
echo   للإيقاف: اقفل الشباك ده أو اضغط Ctrl+C
echo.

dotnet run --project "src\CleverSys.Api\CleverSys.Api.csproj" -c Release

echo.
echo   الخدمة اتقفلت. اضغط أي زرار للخروج.
pause >nul
