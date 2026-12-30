import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import { VitePWA } from 'vite-plugin-pwa'
import { fileURLToPath, URL } from 'node:url'
import { readFileSync } from 'node:fs'
import { execSync } from 'node:child_process'

// API a la que se reenvía /api en el servidor de desarrollo (y en vite preview)
const apiLocal = process.env.API_LOCAL || 'http://localhost:5080'

// Versión visible en Perfil: número del paquete, fecha de compilación y commit
const { version } = JSON.parse(readFileSync(new URL('./package.json', import.meta.url), 'utf8'))
let commit = process.env.VERCEL_GIT_COMMIT_SHA?.slice(0, 7) ?? ''
if (!commit) { try { commit = execSync('git rev-parse --short HEAD', { stdio: ['ignore', 'pipe', 'ignore'] }).toString().trim() } catch { /* sin git */ } }
const fecha = new Date().toISOString().slice(0, 10).replaceAll('-', '.')

// Lo que solo usa la versión para celular se nombra «celular-…» para que el service worker no lo guarde en computadoras
const deCelular = (ids: string[]) => ids.some(i => /\/src\/celular\//.test(i))

export default defineConfig({
  define: { __VERSION_APP__: JSON.stringify([version, fecha, commit].filter(Boolean).join(' · ')) },
  build: {
    target: 'es2022',
    rollupOptions: {
      output: {
        // Lo compartido va en su propio archivo; si no, Rollup lo mete con Framework7 y las computadoras lo descargan
        manualChunks: id => /vite\/preload-helper|commonjsHelpers|plugin-vue:export-helper/.test(id) || /node_modules\/(vue|@vue|vue-router|pinia)\//.test(id.replaceAll('\\', '/')) ? 'base' : (/node_modules\/(framework7|framework7-vue|dom7|ssr-window|htm|swiper|skeleton-elements)\//.test(id.replaceAll('\\', '/')) ? 'celular-framework7' : undefined),
        chunkFileNames: c => (c.name.startsWith('celular') || !deCelular([c.facadeModuleId?.replaceAll('\\', '/') ?? '']) ? 'assets/[name]-[hash].js' : 'assets/celular-[name]-[hash].js'),
        assetFileNames: a => (/Celular/.test(a.names?.[0] ?? '') ? 'assets/celular-[name]-[hash][extname]' : 'assets/[name]-[hash][extname]'),
      },
    },
  },
  plugins: [
    vue(),
    VitePWA({
      registerType: 'prompt',
      includeAssets: ['favicon.svg', 'favicon-32.png', 'apple-touch-icon.png'],
      manifest: {
        name: 'WOW! Time',
        short_name: 'WOW! Time',
        description: 'Asistencia, vacaciones, visitantes y expediente de tu equipo.',
        lang: 'es-MX',
        start_url: '/',
        scope: '/',
        display: 'standalone',
        orientation: 'any',
        background_color: '#F8F9FC',
        theme_color: '#102848',
        categories: ['business', 'productivity'],
        icons: [
          { src: 'pwa-192x192.png', sizes: '192x192', type: 'image/png' },
          { src: 'pwa-512x512.png', sizes: '512x512', type: 'image/png' },
          { src: 'maskable-512x512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' }
        ],
        shortcuts: [
          { name: 'Registrar asistencia', url: '/m/asistencia', icons: [{ src: 'pwa-192x192.png', sizes: '192x192' }] },
          { name: 'Solicitar vacaciones', url: '/m/vacaciones', icons: [{ src: 'pwa-192x192.png', sizes: '192x192' }] }
        ]
      },
      // Service worker propio (src/sw.ts): sin conexión, notificaciones push y actualización controlada por la app
      strategies: 'injectManifest',
      srcDir: 'src',
      filename: 'sw.ts',
      injectManifest: {
        globPatterns: ['**/*.{js,css,html,svg,png,woff2}'],
        // La librería de verificación facial (~3 MB) solo se descarga en el teléfono de quien la usa
        globIgnores: ['**/human.esm-*.js'],
      },
      devOptions: { enabled: false }
    })
  ],
  resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  // En local el front reenvía /api a la API: funciona desde cualquier equipo de la red y en cualquier puerto, sin CORS.
  server: { port: 5173, host: true, proxy: { '/api': { target: apiLocal, changeOrigin: true } } },
  preview: { host: true, proxy: { '/api': { target: apiLocal, changeOrigin: true } } }
})
