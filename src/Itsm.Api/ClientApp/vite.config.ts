import path from 'node:path'
import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: {
      '@': path.resolve(import.meta.dirname, './src'),
    },
  },
  server: {
    // dev 전용: /api 요청을 dotnet run으로 뜬 API(Properties/launchSettings.json 기준 localhost:5012)로 전달.
    // 프로덕션에서는 wwwroot에서 같은 origin으로 서빙되므로 이 설정 자체가 무의미해짐(Phase 5).
    proxy: {
      '/api': {
        target: 'http://localhost:5012',
        changeOrigin: true,
      },
    },
  },
})
