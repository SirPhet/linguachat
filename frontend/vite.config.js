import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

const API = 'http://localhost:5101'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: { '/api': API, '/uploads': API },
  },
  // npm run build → ไฟล์ไปอยู่ใน wwwroot ของ API แล้วเปิดที่ http://localhost:5101 ได้เลย
  build: { outDir: '../backend/LinguaChat.Api/wwwroot', emptyOutDir: true },
})
