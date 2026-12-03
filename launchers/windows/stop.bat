@echo off
chcp 65001 >nul
cd /d "%~dp0"
if not exist docker-compose.yml cd /d "%~dp0..\.."
echo ปิดฐานข้อมูล PostgreSQL (ข้อมูลยังอยู่ เปิดใหม่ด้วย start.bat)
docker compose stop
pause
