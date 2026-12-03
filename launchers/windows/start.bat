@echo off
chcp 65001 >nul
title LinguaChat
cd /d "%~dp0"
if not exist docker-compose.yml cd /d "%~dp0..\.."

echo ==================================================
echo    LinguaChat - กำลังเปิดโปรแกรม
echo ==================================================
echo.

rem ---------- ตรวจโปรแกรมที่ต้องมี ----------
where dotnet >nul 2>nul
if errorlevel 1 goto no_dotnet
dotnet --list-sdks | findstr /b "10." >nul
if errorlevel 1 goto no_dotnet

where docker >nul 2>nul
if errorlevel 1 goto no_docker

docker info >nul 2>nul
if not errorlevel 1 goto docker_ok
echo [..] กำลังเปิด Docker Desktop - ครั้งแรกอาจรอ 1-2 นาที
if exist "%ProgramFiles%\Docker\Docker\Docker Desktop.exe" start "" "%ProgramFiles%\Docker\Docker\Docker Desktop.exe"
for /l %%i in (1,1,90) do (
  docker info >nul 2>nul && goto docker_ok
  timeout /t 2 /nobreak >nul
)
echo [X] Docker ยังไม่พร้อม ลองเปิด Docker Desktop เอง รอจนขึ้นว่า Engine running แล้วดับเบิลคลิก start.bat ใหม่
goto fail
:docker_ok

rem ---------- 1) ฐานข้อมูล ----------
echo [1/3] เปิดฐานข้อมูล PostgreSQL ...
docker compose up -d --wait
if errorlevel 1 (
  echo [X] เปิดฐานข้อมูลไม่สำเร็จ ถ้าเครื่องมี PostgreSQL ตัวอื่นใช้พอร์ต 5432 อยู่ ให้ปิดตัวนั้นก่อน
  goto fail
)

rem ---------- 2) หน้าเว็บ ----------
if exist "backend\LinguaChat.Api\wwwroot\index.html" (
  echo [2/3] หน้าเว็บพร้อมแล้ว
) else (
  echo [2/3] build หน้าเว็บ ...
  where npm >nul 2>nul || goto no_node
  pushd frontend
  call npm install || goto fail_popd
  call npm run build || goto fail_popd
  popd
)

rem ---------- 3) เซิร์ฟเวอร์ ----------
echo [3/3] เปิดเซิร์ฟเวอร์ - ครั้งแรกจะดาวน์โหลด package ประมาณ 1 นาที
echo.
echo    เมื่อพร้อม เบราว์เซอร์จะเปิด http://localhost:5101 ให้เอง
echo    ปิดหน้าต่างนี้ = ปิดโปรแกรม
echo.
if not defined NO_BROWSER start "" powershell -NoProfile -WindowStyle Hidden -Command "for($i=0;$i -lt 300;$i++){try{$null=Invoke-WebRequest 'http://localhost:5101/api/languages' -UseBasicParsing -TimeoutSec 2; Start-Process 'http://localhost:5101'; break}catch{Start-Sleep 1}}"
dotnet run --project backend\LinguaChat.Api --launch-profile http
goto end

:no_dotnet
echo [X] ไม่พบ .NET SDK 10 - กำลังเปิดหน้าดาวน์โหลดให้ ติดตั้งแล้วดับเบิลคลิก start.bat ใหม่
start "" https://dotnet.microsoft.com/download/dotnet/10.0
goto fail

:no_docker
echo [X] ไม่พบ Docker Desktop - กำลังเปิดหน้าดาวน์โหลดให้ ติดตั้งแล้วดับเบิลคลิก start.bat ใหม่
start "" https://www.docker.com/products/docker-desktop/
goto fail

:no_node
echo [X] ไม่พบ Node.js - ต้องใช้เฉพาะตอน build หน้าเว็บใหม่ ดาวน์โหลดที่ https://nodejs.org
goto fail

:fail_popd
popd
:fail
echo.
pause
exit /b 1

:end
pause
