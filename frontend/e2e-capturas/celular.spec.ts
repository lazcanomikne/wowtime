import { test, type Page } from '@playwright/test'
import path from 'node:path'

// Capturas para revisar la versión de celular y la apariencia clara y oscura. Quedan en test-results/capturas (o en DESTINO_CAPTURAS).
const DESTINO = path.resolve(process.cwd(), process.env.DESTINO_CAPTURAS ?? 'test-results/capturas')
const hoy = new Date()
const mediodia = new Date(`${hoy.getFullYear()}-${String(hoy.getMonth() + 1).padStart(2, '0')}-${String(hoy.getDate()).padStart(2, '0')}T12:15:00-06:00`)
const CELULAR = { viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, deviceScaleFactor: 2 }
const PC = { viewport: { width: 1440, height: 900 } }

for (const tema of ['light', 'dark'] as const) {
  const n = tema === 'light' ? 'claro' : 'oscuro'
  const abrir = async (browser: any, correo: string, op: object, bienvenida = false): Promise<Page> => {
    const ctx = await browser.newContext({ locale: 'es-MX', timezoneId: 'America/Monterrey', geolocation: { latitude: 25.68662, longitude: -100.31608 }, permissions: bienvenida ? [] : ['geolocation'], colorScheme: tema, ...op })
    const p = await ctx.newPage()
    p.on('pageerror', (e: Error) => console.log('ERROR JS', p.url(), e.message))
    p.on('console', (m: any) => { if (m.type() === 'error' || m.type() === 'warning') console.log(m.type(), p.url(), m.text().slice(0, 300)) })
    if (bienvenida) await p.addInitScript(() => { // permisos sin contestar, como en un teléfono nuevo
      const q = navigator.permissions.query.bind(navigator.permissions)
      navigator.permissions.query = async (d: any) => (d.name === 'geolocation' ? Object.assign(new EventTarget(), { state: 'prompt', onchange: null, name: 'geolocation' }) as any : q(d))
      Object.defineProperty(Notification, 'permission', { get: () => 'default' })
    })
    else await p.addInitScript(() => localStorage.setItem('wt.bienvenida', '1'))
    await p.clock.setFixedTime(mediodia)
    await p.goto('/login')
    await p.waitForTimeout(600)
    await p.screenshot({ path: path.join(DESTINO, 'celular', `Login_${'isMobile' in op ? 'celular' : 'pc'}_${n}.png`) })
    await p.fill('#email', correo); await p.fill('#pwd', 'WowTime2026!')
    await p.click('[data-prueba="entrar"]')
    await p.waitForURL((u: URL) => !u.pathname.startsWith('/login'))
    return p
  }
  const foto = async (p: Page, nombre: string) => { await p.waitForLoadState('networkidle'); await p.waitForTimeout(1200); await p.screenshot({ path: path.join(DESTINO, 'celular', `${nombre}_${n}.png`) }) }

  test(`Celular ${n}`, async ({ browser }) => {
    const p = await abrir(browser, 'supervisor@wowtime.mx', CELULAR)
    await foto(p, 'Inicio')
    for (const [ruta, nombre] of [['/m/asistencia', 'Asistencia'], ['/m/vacaciones', 'Vacaciones'], ['/mis-solicitudes', 'Solicitudes'], ['/mi-asistencia', 'Mi_asistencia'], ['/aprobaciones', 'Aprobaciones'], ['/notificaciones', 'Notificaciones'], ['/m/invitado', 'Invitado'], ['/perfil', 'Perfil']]) {
      await p.goto(ruta); await foto(p, nombre)
    }
    await p.locator('.pagina-cel > .page-content').evaluate(e => e.scrollTo(0, 420)); await foto(p, 'Perfil_2')
    await p.goto('/perfil#avisos'); await foto(p, 'Perfil_avisos')
    await p.goto('/perfil#equipos'); await foto(p, 'Perfil_equipos')
    await p.goto('/'); await p.waitForTimeout(500); await p.locator('[data-tab-cel="menu"]').tap(); await foto(p, 'Menu')
    await p.context().close()
    const h = await abrir(browser, 'supervisor@wowtime.mx', { ...CELULAR, viewport: { width: 844, height: 390 } }); await foto(h, 'Horizontal'); await h.context().close()
    const b = await abrir(browser, 'colaborador@wowtime.mx', CELULAR, true); await b.waitForTimeout(2500); await foto(b, 'Bienvenida'); await b.context().close()
    const rh = await abrir(browser, 'rh@wowtime.mx', CELULAR)
    await foto(rh, 'RH_inicio')
    for (const [ruta, nombre] of [['/colaboradores', 'RH_colaboradores'], ['/resumen', 'RH_resumen'], ['/asistencia', 'RH_asistencia']]) { await rh.goto(ruta); await foto(rh, nombre) }
    await rh.locator('[data-tab-cel="menu"]').tap(); await foto(rh, 'RH_menu')
    await rh.context().close()
  })

  test(`Computadora ${n}`, async ({ browser }) => {
    const p = await abrir(browser, 'rh@wowtime.mx', PC)
    for (const [ruta, nombre] of [['/', 'PC_inicio'], ['/colaboradores', 'PC_colaboradores'], ['/asistencia', 'PC_asistencia'], ['/vacaciones?tab=calendario', 'PC_calendario'], ['/configuracion/organizacion', 'PC_organigrama'], ['/reportes', 'PC_reportes'], ['/perfil', 'PC_perfil'], ['/control-acceso', 'PC_acceso']]) { await p.goto(ruta); await foto(p, nombre) }
    await p.goto('/perfil'); await p.waitForTimeout(800); await p.screenshot({ path: path.join(DESTINO, 'celular', `PC_perfil_completo_${n}.png`), fullPage: true })
    await p.context().close()
  })
}
