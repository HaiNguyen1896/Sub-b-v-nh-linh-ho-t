@echo off
chcp 65001 >nul
if not exist "%~dp0cai-dat.ps1" (
  echo Hay giai nen toan bo file zip truoc khi chay.
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0cai-dat.ps1" -Go %*
echo.
pause
