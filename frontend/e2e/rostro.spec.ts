import { test } from '@playwright/test'
import { MOVIL, api, entrar, expect } from './utilidades'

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
  await expect(camara.getByText('Coloca tu rostro dentro del óvalo')).toBeVisible({ timeout: 90_000 })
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
