#!/bin/bash
# ปิดฐานข้อมูล PostgreSQL (ข้อมูลยังอยู่ เปิดใหม่ด้วย start.command)
cd "$(dirname "$0")" || exit 1
[ -f docker-compose.yml ] || cd ../.. || exit 1
export PATH="/usr/local/bin:/opt/homebrew/bin:$PATH"
docker compose stop
echo
[ -t 0 ] && read -n 1 -s -r -p "เรียบร้อย กดปุ่มใดก็ได้เพื่อปิดหน้าต่าง"
echo
