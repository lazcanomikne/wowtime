// Qué versión de la app toca en este equipo: celular (Framework7) o computadora/tableta.
// Se decide una sola vez al abrir: girar el teléfono o angostar la ventana de la PC no cambia de versión.
const CLAVE = 'wt.vista'

function leerVista() { try { return localStorage.getItem(CLAVE) } catch { return null } }

/** Teléfono: pantalla táctil sin ratón y con el lado corto de menos de 600 px (en vertical u horizontal). */
export function detectarTelefono(v: { tactil: boolean; sinRaton: boolean; ancho: number; alto: number }) {
  return v.tactil && v.sinRaton && Math.min(v.ancho, v.alto) < 600
}

/** El equipo es un teléfono, sin importar la versión elegida. */
export const equipoTelefono = typeof window !== 'undefined' && detectarTelefono({
  tactil: navigator.maxTouchPoints > 0,
  sinRaton: window.matchMedia('(pointer: coarse)').matches,
  ancho: window.screen.width, alto: window.screen.height,
})

/** Se usa la versión para celular. */
export const esTelefono = equipoTelefono && leerVista() !== 'pc'

/** Cambia de versión y vuelve a cargar: cada una descarga solo lo suyo. */
export function verVersion(v: 'pc' | 'celular') {
  try { v === 'pc' ? localStorage.setItem(CLAVE, 'pc') : localStorage.removeItem(CLAVE) } catch { /* sin almacenamiento */ }
  window.location.assign('/')
}

export const esIos = typeof navigator !== 'undefined' && (/iphone|ipad|ipod/i.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1))
export const esInstalada = () => window.matchMedia('(display-mode: standalone)').matches || (navigator as any).standalone === true
