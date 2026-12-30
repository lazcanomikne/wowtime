import { expect, type Browser, type BrowserContextOptions, type Page } from '@playwright/test'

export const API = 'http://localhost:5081/api/v1'
export const PWD = 'WowTime2026!'
export const MONTERREY = { latitude: 25.6694, longitude: -100.3097 }
export const MOVIL: BrowserContextOptions = { viewport: { width: 390, height: 844 }, screen: { width: 390, height: 844 }, isMobile: true, hasTouch: true, deviceScaleFactor: 2 }

/** Abre un contexto nuevo con sesión iniciada por la pantalla de login. */
export async function entrar(browser: Browser, correo: string, opciones: BrowserContextOptions = {}): Promise<Page> {
  const ctx = await browser.newContext({ locale: 'es-MX', timezoneId: 'America/Monterrey', geolocation: MONTERREY, permissions: ['geolocation'], ...opciones })
  await ctx.addInitScript(() => localStorage.setItem('wt.bienvenida', '1')) // la bienvenida se prueba aparte (celular.spec.ts)
  const p = await ctx.newPage()
  await p.goto('/login')
  await p.fill('#email', correo)
  await p.fill('#pwd', PWD)
  await p.click('[data-prueba="entrar"]')
  await p.waitForURL(u => !u.pathname.startsWith('/login'))
  return p
}

/** Llamada directa a la API (para preparar datos o leer ids). */
export async function api(correo: string, ruta: string, metodo = 'GET', cuerpo?: unknown) {
  const login = await fetch(`${API}/auth/login`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ email: correo, password: PWD }) })
  const { tokenAcceso } = await login.json()
  const r = await fetch(`${API}${ruta}`, { method: metodo, headers: { Authorization: `Bearer ${tokenAcceso}`, 'Content-Type': 'application/json' }, body: cuerpo ? JSON.stringify(cuerpo) : undefined })
  return r.status === 204 ? null : r.json()
}

export function iso(d: Date) { return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}` }
export function lunesEn(dias: number) { const d = new Date(); d.setDate(d.getDate() + dias); while (d.getDay() !== 1) d.setDate(d.getDate() + 1); return d }

/** Avanza el calendario único hasta que el día esté visible y lo selecciona. */
export async function elegirDia(p: Page, fecha: string) {
  for (let i = 0; i < 14 && !(await p.locator(`.cal [data-fecha="${fecha}"]:not(.otro)`).count()); i++) await p.getByLabel('Mes siguiente').first().click()
  await p.locator(`.cal [data-fecha="${fecha}"]`).first().click()
}

export async function confirmar(p: Page) {
  await p.locator('[data-prueba="confirmar"]').click()
}

export { expect }

/**
 * Sustituye SOLO en la prueba los modelos faciales por un rostro sintético (máscara matemática, no una persona) que parpadea.
 * Permite probar de punta a punta el escáner, el registro y la comparación del servidor. Los modelos reales se prueban en rostro.spec.ts.
 */
export async function rostroSintetico(p: Page, semilla = 1) {
  await p.route(/deps\/@vladmandic_human\.js/, async r => {
    const url = new URL(r.request().url())
    if (url.searchParams.has('real')) return r.continue()
    url.searchParams.set('real', '1')
    await r.fulfill({ contentType: 'text/javascript', body: `
      import * as R from ${JSON.stringify(url.pathname + url.search)}
      export * from ${JSON.stringify(url.pathname + url.search)}
      let s = ${semilla}; const azar = () => (s = (s * 16807) % 2147483647) / 2147483647
      const patron = Array.from({ length: 1024 }, () => azar() * 2 - 1)
      export class Human extends R.Human {
        async load() {} async warmup() {}
        async detect(v) {
          await new Promise(ok => setTimeout(ok, 40))
          this.t0 ??= performance.now(); const t = performance.now() - this.t0
          const g = Math.sin(t / 900) * 0.1, prop = v.videoWidth / v.videoHeight
          const meshRaw = this.faceUVMap.map(([u, w]) => {
            const x = (u - 0.5) * 1.02, y = w - 0.5
            const nariz = Math.exp(-(x * x) / 0.006 - (y - 0.04) ** 2 / 0.02) * 0.2, ojos = Math.exp(-((Math.abs(x) - 0.2) ** 2 + (y + 0.1) ** 2) / 0.008) * 0.07
            const z = -Math.sqrt(Math.max(0, 1 - 3 * x * x - 1.7 * y * y)) * 0.6 - nariz + ojos
            return [0.5 + (x * Math.cos(g) - z * Math.sin(g) * 0.6) * 0.62 / prop, 0.47 + y * 0.72, z]
          })
          const parpadea = t % 1600 > 1300 && t % 1600 < 1500
          return { face: [{ meshRaw, boxRaw: [0.3, 0.1, 0.4, 0.7], faceScore: 1, real: 0.93, live: 0.96, rotation: { angle: { yaw: g, pitch: -0.05, roll: 0 } }, embedding: patron }],
            gesture: [{ gesture: 'facing center' }, ...(parpadea ? [{ gesture: 'blink left eye' }] : [])] }
        }
      }` })
  })
}

/** Registra el rostro desde la pantalla de checar (primera vez), con el aviso de privacidad. */
export async function registrarRostro(p: Page) {
  await p.locator('[data-prueba="acepta-aviso"]').check()
  await p.click('[data-prueba="registrar-rostro"]')
  await expect(p.getByText('Rostro registrado')).toBeVisible({ timeout: 60_000 })
  await expect(p.locator('[data-prueba="confirmar-registro"]')).toBeEnabled()
}
