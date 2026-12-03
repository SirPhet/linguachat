#!/usr/bin/env bash
# LinguaChat สำหรับ Linux — รันด้วย ./start.sh (หรือ bash start.sh)
cd "$(dirname "$0")" || exit 1
[ -f docker-compose.yml ] || cd ../.. || exit 1   # ตอนรันจากโฟลเดอร์ launchers/linux ในโปรเจคต้นฉบับ
export PATH="$HOME/.dotnet:$PATH"
URL="http://localhost:5101"
DOCKER="docker"

pause_exit() { echo; [ -t 0 ] && read -r -p "กด Enter เพื่อปิด" _; exit "$1"; }
fail() { echo; echo "[X] $1"; pause_exit 1; }

echo "=================================================="
echo "   LinguaChat - กำลังเปิดโปรแกรม (Linux)"
echo "=================================================="
echo

# ---------- .NET SDK 10 ----------
if ! command -v dotnet >/dev/null || ! dotnet --list-sdks 2>/dev/null | grep -q '^10\.'; then
  fail "ไม่พบ .NET SDK 10 ติดตั้งก่อน เช่น
     Ubuntu/Debian : sudo apt install dotnet-sdk-10.0
     Fedora        : sudo dnf install dotnet-sdk-10.0
     Arch          : sudo pacman -S dotnet-sdk
     distro อื่น    : https://learn.microsoft.com/dotnet/core/install/linux"
fi

# ---------- Docker ----------
command -v docker >/dev/null || fail "ไม่พบ Docker ติดตั้งตามคู่มือของ distro: https://docs.docker.com/engine/install/"

docker_err=$(docker info 2>&1 >/dev/null)
if [ $? -ne 0 ]; then
  if echo "$docker_err" | grep -qi "permission denied"; then
    echo "[!] บัญชีนี้ยังไม่มีสิทธิ์ใช้ Docker - จะใช้ sudo แทน (อาจต้องใส่รหัสผ่านเครื่อง)"
    echo "    ถ้าไม่อยากใส่ทุกครั้ง รันครั้งเดียว: sudo usermod -aG docker \$USER แล้ว log out / log in ใหม่"
    DOCKER="sudo docker"
  fi
  if ! $DOCKER info >/dev/null 2>&1; then
    echo "[..] Docker ยังไม่ทำงาน กำลังเปิด ..."
    if systemctl --user list-unit-files docker-desktop.service >/dev/null 2>&1; then
      systemctl --user start docker-desktop
    else
      sudo systemctl start docker
    fi
    for _ in $(seq 60); do $DOCKER info >/dev/null 2>&1 && break; sleep 2; done
    $DOCKER info >/dev/null 2>&1 || fail "เปิด Docker ไม่สำเร็จ ลองรัน: sudo systemctl enable --now docker แล้วรัน ./start.sh ใหม่"
  fi
fi

$DOCKER compose version >/dev/null 2>&1 || fail "ต้องมี Docker Compose v2 (คำสั่ง docker compose) เช่น
     Ubuntu/Debian : sudo apt install docker-compose-plugin
     Fedora        : sudo dnf install docker-compose-plugin"

# ---------- 1) ฐานข้อมูล ----------
echo "[1/3] เปิดฐานข้อมูล PostgreSQL ..."
$DOCKER compose up -d || fail "เปิดฐานข้อมูลไม่สำเร็จ ถ้าเครื่องมี PostgreSQL ตัวอื่นใช้พอร์ต 5432 อยู่ ให้ปิดก่อน: sudo systemctl stop postgresql"
for _ in $(seq 60); do $DOCKER compose exec -T db pg_isready -U linguachat -d linguachat >/dev/null 2>&1 && break; sleep 1; done

# ---------- 2) หน้าเว็บ ----------
if [ -f backend/LinguaChat.Api/wwwroot/index.html ]; then
  echo "[2/3] หน้าเว็บพร้อมแล้ว"
else
  echo "[2/3] build หน้าเว็บ ..."
  command -v npm >/dev/null || fail "ไม่พบ Node.js - ติดตั้งที่ https://nodejs.org"
  (cd frontend && npm install && npm run build) || fail "build หน้าเว็บไม่สำเร็จ"
fi

# ---------- 3) เซิร์ฟเวอร์ ----------
echo "[3/3] เปิดเซิร์ฟเวอร์ - ครั้งแรกจะดาวน์โหลด package ประมาณ 1 นาที"
echo
echo "   เปิดเบราว์เซอร์ไปที่ $URL (ถ้าไม่เปิดเอง)"
echo "   ปิดโปรแกรม: กด Ctrl+C"
echo
is_up() {
  if command -v curl >/dev/null; then curl -sf "$URL/api/languages" >/dev/null 2>&1
  else wget -q -O /dev/null "$URL/api/languages" 2>/dev/null; fi
}
if [ -z "$NO_BROWSER" ] && command -v xdg-open >/dev/null; then
  ( for _ in $(seq 300); do is_up && { xdg-open "$URL" >/dev/null 2>&1; break; }; sleep 1; done ) &
  OPENER=$!
  trap 'kill $OPENER 2>/dev/null' EXIT
fi
dotnet run --project backend/LinguaChat.Api --launch-profile http
