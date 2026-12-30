import { expect, test, type Page } from '@playwright/test'
import { spawn, spawnSync, type ChildProcess } from 'node:child_process'
import { rmSync } from 'node:fs'

const CARPETA = 'node_modules/.tmp/dist-pwa'
const VITE = 'node_modules/vite/bin/vite.js'
const compilar = (etiqueta: string) => {
  const r = spawnSync(process.execPath, [VITE, 'build', '--outDir', CARPETA, '--emptyOutDir'], { env: { ...process.env, VERCEL_GIT_COMMIT_SHA: etiqueta }, encoding: 'utf8' })
  if (r.status !== 0) throw new Error(r.stderr)
}
let servidor: ChildProcess
test.beforeAll(async () => {
  test.setTimeout(240_000)
  compilar('aaaaaaa')
  servidor = spawn(process.execPath, [VITE, 'preview', '--outDir', CARPETA, '--port', '5176', '--strictPort'], { env: { ...process.env, API_LOCAL: 'http://localhost:5083' } })
  for (let i = 0; i < 60; i++) { try { if ((await fetch('http://localhost:5176')).ok) return } catch { /* aún no */ } await new Promise(r => setTimeout(r, 500)) }
})
test.afterAll(() => { servidor?.kill(); rmSync(CARPETA, { recursive: true, force: true }) })

const version = (p: Page) => p.locator('.perfil-m .version')
async function esperarSw(p: Page) { await p.evaluate(async () => { await navigator.serviceWorker.ready; while (!navigator.serviceWorker.controller) await new Promise(r => setTimeout(r, 100)) }) }

test('La app instalada se actualiza sola, abre sin conexión y recibe notificaciones push', async ({ browser }) => {
  const ctx = await browser.newContext({
    viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, permissions: ['geolocation', 'notifications'], geolocation: { latitude: 25.6694, longitude: -100.3097 },
    userAgent: 'Mozilla/5.0 (Linux; Android 15; Pixel 9) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Mobile Safari/537.36',
  })
  await ctx.addInitScript(() => localStorage.setItem('wt.bienvenida', '1'))
  const p = await ctx.newPage()
  const errores: string[] = []
  p.on('pageerror', e => errores.push(e.message))
  await p.goto('/login'); await p.fill('#email', 'colaborador@wowtime.mx'); await p.fill('#pwd', 'WowTime2026!'); await p.click('[data-prueba="entrar"]')
  await p.waitForURL('/')
  await esperarSw(p)
  await p.goto('/perfil')
  await expect(version(p)).toContainText('aaaaaaa')

  // ── Sin conexión: abre con los últimos datos ──
  await p.goto('/'); await p.waitForLoadState('networkidle')
  await ctx.setOffline(true)
  await p.reload()
  await expect(p.locator('.registrar')).toBeVisible()
  await expect(p.locator('.flotante .pastilla')).toBeVisible()
  await ctx.setOffline(false)

  // ── Push: el service worker muestra el aviso ──
  const cdp = await ctx.newCDPSession(p)
  const registro = new Promise<string>(ok => cdp.on('ServiceWorker.workerRegistrationUpdated', e => { if (e.registrations[0]) ok(e.registrations[0].registrationId) }))
  await cdp.send('ServiceWorker.enable')
  await cdp.send('ServiceWorker.deliverPushMessage', { origin: 'http://localhost:5176', registrationId: await registro, data: JSON.stringify({ titulo: 'Vacaciones aprobadas', mensaje: 'Del 4 al 8 de enero', enlace: '/mis-solicitudes', etiqueta: 'n1', sinLeer: 1 }) })
  await expect.poll(() => p.evaluate(async () => (await (await navigator.serviceWorker.ready).getNotifications()).map(n => `${n.title}|${n.body}|${n.data.enlace}`))).toEqual(['Vacaciones aprobadas|Del 4 al 8 de enero|/mis-solicitudes'])

  // ── Se publica una versión nueva con la persona a mitad de una captura ──
  await p.goto('/solicitar-permiso')
  await p.waitForTimeout(10_500) // ya no está «recién abierta»
  compilar('bbbbbbb')
  await p.evaluate(async () => { await (await navigator.serviceWorker.getRegistration())!.update() })
  await expect(p.locator('[data-prueba="version-nueva"]')).toBeVisible()
  await p.waitForTimeout(1500)
  await expect(p).toHaveURL(/solicitar-permiso/) // no la interrumpe

  // ── Al cambiar de pantalla entra sola, sin reinstalar ni volver a iniciar sesión ──
  await p.locator('[data-tab-cel="perfil"]').tap()
  await expect(version(p)).toContainText('bbbbbbb')
  await expect(p.locator('[data-prueba="version-nueva"]')).toHaveCount(0)
  expect(errores).toEqual([])
  await ctx.close()
})

test('La computadora no descarga la versión para celular y abre sin conexión', async ({ browser }) => {
  const ctx = await browser.newContext({ viewport: { width: 1440, height: 900 } })
  const p = await ctx.newPage()
  const deCelular: string[] = []
  p.on('request', r => { if (/\/assets\/celular-/.test(r.url())) deCelular.push(r.url()) })
  await p.goto('/login')
  await p.evaluate(() => navigator.serviceWorker.ready.then(() => 0))
  await p.waitForFunction(() => !!navigator.serviceWorker.controller)
  expect(deCelular).toEqual([])
  await ctx.setOffline(true)
  await p.reload()
  await expect(p.locator('#email')).toBeVisible()
  await ctx.close()
})
