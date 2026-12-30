import { test, type Page } from '@playwright/test'
import { MOVIL, PWD, entrar, expect } from './utilidades'

// Versión para celular: detección del equipo, menú flotante, bienvenida, apariencia y perfil.
const CORREO = 'colaborador@wowtime.mx'
const pastilla = (p: Page) => p.locator('.flotante .pastilla')
const tab = (p: Page, k: string) => p.locator(`[data-tab-cel="${k}"]`)

test('Detecta teléfono, computadora y tableta', async ({ browser }) => {
  const casos: [string, object, boolean][] = [
    ['teléfono vertical', MOVIL, true],
    ['teléfono horizontal', { ...MOVIL, viewport: { width: 844, height: 390 }, screen: { width: 844, height: 390 } }, true],
    ['computadora con ventana angosta', { viewport: { width: 400, height: 800 }, screen: { width: 1920, height: 1080 } }, false],
    ['tableta', { ...MOVIL, viewport: { width: 820, height: 1180 }, screen: { width: 820, height: 1180 } }, false],
  ]
  for (const [nombre, op, celular] of casos) {
    const p = await entrar(browser, CORREO, op)
    const bajados: string[] = []
    p.on('request', r => bajados.push(r.url()))
    await p.reload()
    await p.waitForLoadState('networkidle')
    await expect(pastilla(p), nombre).toHaveCount(celular ? 1 : 0)
    await expect(p.locator('.marco'), nombre).toHaveCount(celular ? 0 : 1)
    expect(bajados.some(u => /framework7/.test(u)), `${nombre}: Framework7`).toBe(celular)
    await p.context().close()
  }
})

test('Menú flotante: toque, arrastre y regreso a la pantalla principal', async ({ browser }) => {
  const p = await entrar(browser, 'supervisor@wowtime.mx', MOVIL)
  await tab(p, 'solicitudes').tap()
  await expect(p).toHaveURL(/mis-solicitudes/)
  await p.goto('/solicitar-permiso')
  await tab(p, 'solicitudes').tap() // la pestaña ya estaba activa: vuelve a su pantalla principal
  await expect(p).toHaveURL(/mis-solicitudes/)
  await tab(p, 'menu').tap()
  const hoja = p.locator('.hoja-menu')
  await expect(hoja).toHaveClass(/modal-in/)
  await p.waitForTimeout(500)
  await hoja.getByText('Mi expediente').tap()
  await expect(p).toHaveURL(/mi-expediente/)
  await expect(p.locator('.sheet-backdrop')).not.toHaveClass(/backdrop-in/)
  await p.waitForTimeout(500)

  // Deslizar el dedo de Inicio a Perfil
  const a = (await tab(p, 'inicio').boundingBox())!, b = (await tab(p, 'perfil').boundingBox())!
  const cdp = await p.context().newCDPSession(p)
  const y = a.y + a.height / 2
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: a.x + 30, y }] })
  for (let i = 1; i <= 6; i++) await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: a.x + 30 + ((b.x - a.x) * i) / 6, y }] })
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] })
  await expect(p).toHaveURL(/perfil/)
  await p.context().close()
})

test('Apariencia: se guarda en la cuenta y vale en los demás equipos', async ({ browser }) => {
  const p = await entrar(browser, CORREO, { ...MOVIL, colorScheme: 'light' })
  await p.goto('/perfil')
  const guardado = p.waitForResponse(r => r.url().endsWith('/me/preferencias') && r.request().method() === 'PUT')
  await p.locator('[data-prueba="tema-oscuro"]').tap()
  await expect(p.locator('html')).toHaveClass(/dark/)
  expect((await guardado).ok()).toBe(true)
  await p.reload()
  await expect(p.locator('html')).toHaveClass(/dark/)
  const pc = await entrar(browser, CORREO, { colorScheme: 'light' })
  await expect(pc.locator('html')).toHaveClass(/dark/)
  await pc.goto('/perfil')
  await pc.click('[data-prueba="tema-auto"]')
  await expect(pc.locator('html')).not.toHaveClass(/dark/)
  await pc.emulateMedia({ colorScheme: 'dark' })
  await expect(pc.locator('html')).toHaveClass(/dark/)
  await Promise.all([p.context().close(), pc.context().close()])
})

test('Perfil en celular: hojas, equipos, versión de computadora y contraseña', async ({ browser }) => {
  const correo = 'maria.fernandez@wowtime.mx'
  const otra = await entrar(browser, correo)
  const p = await entrar(browser, correo, MOVIL)
  await p.goto('/perfil')
  await p.locator('[data-prueba="perfil-contacto"]').tap()
  await p.waitForLoadState('networkidle')
  await p.fill('#pf-tel', '8111112222')
  await p.locator('[data-prueba="guardar-contacto"]').tap()
  await expect(p.locator('.aviso').first()).toBeVisible()
  await p.locator('[data-prueba="cerrar-hoja"]').tap()

  // Cerrar a distancia la sesión de la computadora
  await p.goto('/perfil#equipos')
  await expect(p.getByText('Este equipo', { exact: true })).toBeVisible()
  const antes = await p.locator('[data-prueba="sesion"]').count()
  expect(antes).toBeGreaterThan(1)
  await p.locator('[data-prueba="sesion"]').getByRole('button', { name: 'Cerrar' }).first().tap()
  await p.locator('[data-prueba="confirmar"]').tap()
  await expect(p.locator('[data-prueba="sesion"]')).toHaveCount(antes - 1)
  await p.locator('[data-prueba="cerrar-hoja"]').tap()

  // Apagar una categoría de avisos
  await p.goto('/perfil#avisos')
  const interruptor = p.locator('[data-prueba="aviso-cumpleanos"]')
  await expect(interruptor).toHaveAttribute('aria-checked', 'true')
  await interruptor.tap()
  await expect(interruptor).toHaveAttribute('aria-checked', 'false')
  await p.waitForLoadState('networkidle')
  await p.reload()
  await expect(p.locator('[data-prueba="aviso-cumpleanos"]')).toHaveAttribute('aria-checked', 'false')
  await p.locator('[data-prueba="cerrar-hoja"]').tap()

  // Ir y volver de la versión de computadora
  await p.locator('[data-prueba="version-pc"]').tap()
  await expect(p.locator('.marco')).toBeVisible()
  await p.locator('[data-prueba="menu-usuario"]').tap()
  await p.getByText('Ver versión para celular').tap()
  await expect(pastilla(p)).toBeVisible()
  await Promise.all([p.context().close(), otra.context().close()])
})

test('Bienvenida: pide compartir la ubicación una sola vez', async ({ browser }) => {
  const ctx = await browser.newContext({ locale: 'es-MX', timezoneId: 'America/Monterrey', permissions: ['geolocation'], geolocation: { latitude: 25.6694, longitude: -100.3097 }, ...MOVIL })
  // Teléfono nuevo: el permiso está sin contestar hasta que la app pide la posición
  await ctx.addInitScript(() => {
    let pedida = !!localStorage.getItem('prueba.pedida')
    const q = navigator.permissions.query.bind(navigator.permissions)
    navigator.permissions.query = async (d: any) => (d.name === 'geolocation' && !pedida ? Object.assign(new EventTarget(), { state: 'prompt', name: d.name, onchange: null }) as any : q(d))
    const g = navigator.geolocation.getCurrentPosition.bind(navigator.geolocation)
    navigator.geolocation.getCurrentPosition = (...a: any) => { pedida = true; localStorage.setItem('prueba.pedida', '1'); (g as any)(...a) }
  })
  const p = await ctx.newPage()
  await p.goto('/login'); await p.fill('#email', CORREO); await p.fill('#pwd', PWD); await p.click('[data-prueba="entrar"]')
  const hoja = p.locator('[data-prueba="bienvenida"]')
  await expect(hoja).toHaveClass(/modal-in/)
  await p.waitForTimeout(500)
  expect(await p.evaluate(() => localStorage.getItem('prueba.pedida'))).toBeNull() // no pide nada sin un toque
  await p.locator('[data-prueba="permiso-ubicacion"]').tap()
  await expect(p.locator('[data-prueba="permiso-ubicacion"]')).toHaveCount(0)
  if (await hoja.evaluate(e => e.classList.contains('modal-in'))) await p.locator('[data-prueba="bienvenida-cerrar"]').tap().catch(() => {})
  await expect(hoja).not.toHaveClass(/modal-in/)
  await p.reload()
  await p.waitForTimeout(3000)
  await expect(hoja).not.toHaveClass(/modal-in/)
  await ctx.close()
})
