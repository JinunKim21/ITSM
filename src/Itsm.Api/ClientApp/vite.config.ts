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
    //
    // changeOrigin: false — Host 헤더를 localhost:5173 그대로 넘긴다. API가 Entra 로그인의 돌아올 주소(redirect_uri)를
    // 요청 Host로 만들기 때문에, 5012로 바뀌면 앱 등록의 http://localhost:5173/signin-oidc와 맞지 않는다.
    // /signin-oidc, /signout-callback-oidc: Entra 로그인·로그아웃 후 브라우저가 돌아오는 경로(API가 처리).
    proxy: {
      '/api': { target: 'http://localhost:5012', changeOrigin: false },
      '/signin-oidc': { target: 'http://localhost:5012', changeOrigin: false },
      '/signout-callback-oidc': { target: 'http://localhost:5012', changeOrigin: false },
    },
  },
})
