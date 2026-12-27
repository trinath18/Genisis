import react from '@vitejs/plugin-react'
import { defineConfig, loadEnv } from 'vite'

export default defineConfig(({ command, mode }) => {
  const env = loadEnv(mode, process.cwd(), 'VITE_')
  // On the web the API is the server the page came from. A phone app has no such server, so its build must be told.
  if (command === 'build' && mode === 'mobile' && !/^https:\/\//.test(env.VITE_API_URL ?? '')) {
    throw new Error('Set VITE_API_URL to the https address of the member API in .env.mobile (see .env.mobile.example).')
  }
  return {
    plugins: [react()],
    // Nothing is inlined as data: URLs, which the server's content security policy does not allow for fonts.
    build: { assetsInlineLimit: 0 },
    server: { port: 5173, proxy: { '/api': 'http://localhost:5100' } },
  }
})
