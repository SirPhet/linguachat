#!/usr/bin/env bash
# ปิดฐานข้อมูล PostgreSQL (ข้อมูลยังอยู่ เปิดใหม่ด้วย ./start.sh)
cd "$(dirname "$0")" || exit 1
[ -f docker-compose.yml ] || cd ../.. || exit 1
if docker info >/dev/null 2>&1; then docker compose stop; else sudo docker compose stop; fi
