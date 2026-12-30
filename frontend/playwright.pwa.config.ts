import { defineConfig } from '@playwright/test'

// Pruebas de la app instalada: compila dos versiones de verdad y comprueba el service worker (actualización, sin conexión y push).
// channel «chromium»: el navegador completo; el reducido no muestra notificaciones.
export default defineConfig({
  testDir: './e2e-pwa',
  timeout: 240_000,
  expect: { timeout: 20_000 },
  workers: 1,
  reporter: 'list',
  use: { baseURL: 'http://localhost:5176', locale: 'es-MX', timezoneId: 'America/Monterrey', trace: 'retain-on-failure', channel: 'chromium' },
  webServer: { command: 'node scripts/e2e-api.mjs 5083 12:15 http://localhost:5176', url: 'http://localhost:5083/api/v1/salud', timeout: 300_000, reuseExistingServer: false, stdout: 'pipe' },
})
