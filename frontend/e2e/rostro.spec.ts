import { test } from '@playwright/test'
import { MOVIL, api, entrar, expect, registrarRostro, rostroSintetico } from './utilidades'

// Verificación facial en el navegador con la cámara simulada de Chromium (no muestra un rostro):
// comprueba el aviso de privacidad, que la librería y los modelos cargan y analizan el video, y la revisión de RH.
// La coincidencia de rostros se prueba en el back (VerificacionFacialTests) con patrones sintéticos.
test('6. Verificación facial: aviso, cámara con modelos cargados y revisión de RH', async ({ browser }) => {
  const correo = 'colaborador@wowtime.mx'
  const yo = await api(correo, '/me')
  const p = await entrar(browser, correo, { ...MOVIL, permissions: ['geolocation', 'camera'] })
  await p.goto('/perfil#rostro')
  const seccion = p.locator('#rostro')
  await expect(seccion.getByRole('heading', { name: 'Verificación facial' })).toBeVisible()
  await expect(seccion.getByText('Aviso de privacidad de datos biométricos')).toBeVisible()
  const boton = p.locator('[data-prueba="registrar-rostro"]')
  await expect(boton).toBeDisabled()
  await seccion.screenshot({ path: 'test-results/rostro-perfil.png' })
  await p.locator('[data-prueba="acepta-aviso"]').check()
  await expect(boton).toBeEnabled()
  await boton.click()

  const camara = p.getByRole('dialog', { name: 'Registrar mi rostro' })
  await expect(camara).toBeVisible()
  // Con los modelos cargados y la cámara simulada (sin rostro) pide colocar el rostro
  await expect(camara.getByText('Coloca tu rostro en el marco')).toBeVisible({ timeout: 90_000 })
  await expect(camara.getByText('Persona real')).toBeVisible()
  await p.screenshot({ path: 'test-results/rostro-camara.png' })
  await camara.getByRole('button', { name: 'Cancelar' }).click()
  await expect(camara).toBeHidden()

  // RH ve la tarjeta en la ficha del colaborador
  const rh = await entrar(browser, 'rh@wowtime.mx')
  await rh.goto(`/colaboradores/${yo.colaborador.id}?tab=laborales`)
  const tarjeta = rh.locator('#rostro')
  await expect(tarjeta.getByRole('heading', { name: 'Verificación facial' })).toBeVisible()
  await expect(tarjeta.getByText('Aún no registra su rostro')).toBeVisible()
  await tarjeta.screenshot({ path: 'test-results/rostro-ficha.png' })
  await expect(rh.getByText('Verificación facial', { exact: true }).first()).toBeVisible()
})

test('7. Computadora: registra el rostro, otra cara no pasa, la suya sí, y RH confirma', async ({ browser }) => {
  const correo = 'daniela.torres@wowtime.mx'
  const yo = await api(correo, '/me')
  const p = await entrar(browser, correo, { permissions: ['geolocation', 'camera'] })
  await rostroSintetico(p, 5)
  await p.locator('[data-prueba="checar"]').click()
  await expect(p.getByRole('heading', { name: 'Registra tu rostro para checar' })).toBeVisible()
  await registrarRostro(p)

  // Otra cara con la misma sesión: el servidor la rechaza y no hay checada
  const otra = await p.context().newPage()
  await rostroSintetico(otra, 99)
  await otra.goto('/m/asistencia')
  await otra.click('[data-prueba="confirmar-registro"]')
  await expect(otra.getByText('Tu rostro no coincide con tu registro facial')).toBeVisible({ timeout: 30_000 })
  await otra.keyboard.press('Escape')
  await expect(otra.getByRole('dialog')).toBeHidden()
  await expect(otra.getByRole('heading', { name: 'Entrada registrada' })).toBeHidden()
  await otra.close()

  await p.click('[data-prueba="confirmar-registro"]')
  await expect(p.getByText('100 % de coincidencia')).toBeVisible({ timeout: 30_000 })
  await expect(p.getByRole('dialog')).toBeHidden()
  await expect(p.getByRole('heading', { name: 'Entrada registrada' })).toBeVisible()
  await p.screenshot({ path: 'test-results/rostro-pc-hecho.png' })

  const rh = await entrar(browser, 'rh@wowtime.mx')
  await rh.goto('/asistencia')
  const sello = rh.locator('tr', { hasText: yo.colaborador.apellidos }).locator('.sello-rostro')
  await expect(sello).toHaveAttribute('title', /por confirmar/)
  await rh.goto(`/colaboradores/${yo.colaborador.id}?tab=laborales`)
  await rh.click('[data-prueba="aprobar-rostro"]')
  await expect(rh.locator('#rostro').getByText('Aprobado')).toBeVisible()
  await rh.goto('/asistencia')
  await expect(sello).toHaveAttribute('title', /verificado: 100 %/)
  await rh.screenshot({ path: 'test-results/rostro-asistencia.png' })
})
