#!/bin/bash
# LinguaChat สำหรับ macOS — ดับเบิลคลิกไฟล์นี้ใน Finder
cd "$(dirname "$0")" || exit 1
[ -f docker-compose.yml ] || cd ../.. || exit 1   # ตอนรันจากโฟลเดอร์ launchers/mac ในโปรเจคต้นฉบับ
export PATH="/usr/local/share/dotnet:/usr/local/bin:/opt/homebrew/bin:$HOME/.dotnet:$PATH"
URL="http://localhost:5101"

pause_exit() { echo; [ -t 0 ] && read -n 1 -s -r -p "กดปุ่มใดก็ได้เพื่อปิดหน้าต่าง"; echo; exit "$1"; }
fail() { echo; echo "[X] $1"; pause_exit 1; }

echo "=================================================="
echo "   LinguaChat - กำลังเปิดโปรแกรม (macOS)"
echo "=================================================="
echo

# ---------- ตรวจโปรแกรมที่ต้องมี ----------
if ! command -v dotnet >/dev/null || ! dotnet --list-sdks 2>/dev/null | grep -q '^10\.'; then
  open "https://dotnet.microsoft.com/download/dotnet/10.0" 2>/dev/null
  fail "ไม่พบ .NET SDK 10 - เปิดหน้าดาวน์โหลดให้แล้ว (เลือก macOS Installer ให้ตรงกับชิป Apple หรือ Intel) ติดตั้งแล้วดับเบิลคลิก start.command ใหม่"
fi
if ! command -v docker >/dev/null; then
  open "https://www.docker.com/products/docker-desktop/" 2>/dev/null
  fail "ไม่พบ Docker Desktop - เปิดหน้าดาวน์โหลดให้แล้ว ติดตั้งแล้วดับเบิลคลิก start.command ใหม่"
fi
if ! docker info >/dev/null 2>&1; then
  echo "[..] กำลังเปิด Docker Desktop - ครั้งแรกอาจรอ 1-2 นาที"
  open -a Docker 2>/dev/null
  for _ in $(seq 90); do docker info >/dev/null 2>&1 && break; sleep 2; done
  docker info >/dev/null 2>&1 || fail "Docker ยังไม่พร้อม ลองเปิด Docker Desktop เอง รอจนขึ้นว่า Engine running แล้วดับเบิลคลิก start.command ใหม่"
fi

# ---------- 1) ฐานข้อมูล ----------
echo "[1/3] เปิดฐานข้อมูล PostgreSQL ..."
docker compose up -d || fail "เปิดฐานข้อมูลไม่สำเร็จ ถ้าเครื่องมี PostgreSQL ตัวอื่นใช้พอร์ต 5432 อยู่ (เช่น Postgres.app) ให้ปิดก่อน"
for _ in $(seq 60); do docker compose exec -T db pg_isready -U linguachat -d linguachat >/dev/null 2>&1 && break; sleep 1; done

# ---------- 2) หน้าเว็บ ----------
if [ -f backend/LinguaChat.Api/wwwroot/index.html ]; then
  echo "[2/3] หน้าเว็บพร้อมแล้ว"
else
  echo "[2/3] build หน้าเว็บ ..."
  command -v npm >/dev/null || fail "ไม่พบ Node.js - ดาวน์โหลดที่ https://nodejs.org"
  (cd frontend && npm install && npm run build) || fail "build หน้าเว็บไม่สำเร็จ"
fi

# ---------- 3) เซิร์ฟเวอร์ ----------
echo "[3/3] เปิดเซิร์ฟเวอร์ - ครั้งแรกจะดาวน์โหลด package ประมาณ 1 นาที"
echo
echo "   เมื่อพร้อม เบราว์เซอร์จะเปิด $URL ให้เอง"
echo "   ปิดโปรแกรม: กด Ctrl+C หรือปิดหน้าต่างนี้"
echo
if [ -z "$NO_BROWSER" ]; then
  ( for _ in $(seq 300); do
      curl -sf "$URL/api/languages" >/dev/null 2>&1 && { open "$URL"; break; }
      sleep 1
    done ) &
  OPENER=$!
  trap 'kill $OPENER 2>/dev/null' EXIT
fi
dotnet run --project backend/LinguaChat.Api --launch-profile http
