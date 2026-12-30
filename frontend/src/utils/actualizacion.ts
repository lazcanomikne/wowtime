// Actualización sin reinstalar: el service worker busca una versión nueva y la app la aplica sola en un momento seguro.
import { ref } from 'vue'
import { registerSW } from 'virtual:pwa-register'
import type { Router } from 'vue-router'
import { esTelefono } from './dispositivo'

export const VERSION = __VERSION_APP__
export const hayVersionNueva = ref(false)
export const buscando = ref(false)

const CADA = 15 * 60_000
const inicio = Date.now()
let registro: ServiceWorkerRegistration | undefined
let aplicar: ((recargar?: boolean) => Promise<void>) | undefined
let router: Router | undefined

/** Momento seguro: sin capturas a medias (formularios, checada, ventanas abiertas). */
function esSeguro() {
  if (router?.currentRoute.value.meta.captura) return false
  if (document.querySelector('.velo, .captura, .popup.modal-in, .sheet-modal.modal-in')) return false
  const a = document.activeElement
  return !(a instanceof HTMLInputElement || a instanceof HTMLTextAreaElement || a instanceof HTMLSelectElement)
}

export async function actualizarAhora() { await aplicar?.(true) }
function aplicarSiSePuede() { if (hayVersionNueva.value && esSeguro()) actualizarAhora() }

/** Pregunta al servidor si hay una versión nueva. */
export async function buscarActualizacion() {
  if (!registro || !navigator.onLine) return
  buscando.value = true
  try { await registro.update() } catch { /* sin conexión: se intenta después */ } finally { buscando.value = false }
}

export function iniciarActualizaciones(r: Router) {
  router = r
  aplicar = registerSW({
    immediate: true,
    onNeedRefresh() {
      hayVersionNueva.value = true
      // Recién abierta: se cambia de una vez. Si ya se está usando, espera un momento seguro o el botón «Actualizar».
      if (Date.now() - inicio < 10_000) aplicarSiSePuede()
    },
    onRegisteredSW(_url, reg) {
      registro = reg
      // El service worker guarda la versión para celular solo en los equipos que la usan
      if (esTelefono) navigator.serviceWorker.ready.then(r => r.active?.postMessage({ type: 'CELULAR' }))
      setInterval(buscarActualizacion, CADA)
    },
  })
  // Al cambiar de pantalla o al dejar la app en segundo plano nadie pierde lo que hacía
  r.afterEach(() => { setTimeout(aplicarSiSePuede, 400) })
  document.addEventListener('visibilitychange', () => { document.visibilityState === 'hidden' ? aplicarSiSePuede() : buscarActualizacion() })
  window.addEventListener('online', buscarActualizacion)
}
