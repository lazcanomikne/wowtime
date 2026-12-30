// Notificaciones push de este equipo: permiso, suscripción y sincronización con la cuenta.
import { ref } from 'vue'
import { api } from '@/api'
import { esInstalada, esIos } from './dispositivo'

/** instalar: en iPhone solo funcionan con la app en la pantalla de inicio. */
export type EstadoPush = 'cargando' | 'no-soportado' | 'instalar' | 'sin-servidor' | 'bloqueado' | 'inactivo' | 'activo'
export const estadoPush = ref<EstadoPush>('cargando')
const CLAVE = 'wt.push'
let clavePublica: string | null = null

const bytes = (b64: string) => Uint8Array.from(atob(b64.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(b64.length / 4) * 4, '=')), c => c.charCodeAt(0))
const recordar = (uid: number | null) => { try { uid ? localStorage.setItem(CLAVE, String(uid)) : localStorage.removeItem(CLAVE) } catch { /* sin almacenamiento */ } }
const recordado = () => { try { return Number(localStorage.getItem(CLAVE)) } catch { return 0 } }
const soportado = () => 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window

async function registro() {
  // Con el service worker sin instalar (desarrollo) `ready` nunca termina
  const r = await navigator.serviceWorker.getRegistration()
  if (!r) throw new Error('La app aún no termina de instalarse en este equipo. Vuelve a intentarlo en un momento.')
  return navigator.serviceWorker.ready
}

async function suscribir(uid: number) {
  const reg = await registro()
  const clave = bytes(clavePublica!)
  let s = await reg.pushManager.getSubscription()
  const actual = s?.options.applicationServerKey
  if (s && actual && !iguales(new Uint8Array(actual), clave)) { await s.unsubscribe(); s = null } // el servidor cambió de llaves
  s ??= await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: clave })
  const j = s.toJSON()
  await api.post('/me/push', { endpoint: j.endpoint, keys: j.keys })
  recordar(uid)
  estadoPush.value = 'activo'
}
const iguales = (a: Uint8Array, b: Uint8Array) => a.length === b.length && a.every((x, i) => x === b[i])

/** Al abrir la app: calcula el estado y, si esta persona ya las tenía activas aquí, renueva la suscripción. */
export async function prepararPush(uid: number, push: { disponible: boolean; clavePublica: string | null }) {
  clavePublica = push.clavePublica
  if (!push.disponible) { estadoPush.value = 'sin-servidor'; return }
  if (!soportado()) { estadoPush.value = esIos && !esInstalada() ? 'instalar' : 'no-soportado'; return }
  if (Notification.permission === 'denied') { estadoPush.value = 'bloqueado'; return }
  estadoPush.value = 'inactivo'
  if (Notification.permission === 'granted' && recordado() === uid) await suscribir(uid).catch(() => { /* se puede activar de nuevo a mano */ })
}

/** Pide el permiso (debe llamarse desde un toque) y activa los avisos en este equipo. */
export async function activarPush(uid: number) {
  const p = await Notification.requestPermission()
  if (p === 'denied') { estadoPush.value = 'bloqueado'; return false }
  if (p !== 'granted') return false
  await suscribir(uid)
  return true
}

/** Apaga los avisos de este equipo. Con `servidor: false` solo limpia el equipo (el cierre de sesión ya avisa al servidor). */
export async function desactivarPush(opciones: { servidor?: boolean; olvidar?: boolean } = {}) {
  const { servidor = true, olvidar = true } = opciones
  if (soportado()) {
    const s = await (await navigator.serviceWorker.getRegistration())?.pushManager.getSubscription()
    if (s) {
      if (servidor) await api.post('/me/push/baja', { endpoint: s.endpoint })
      await s.unsubscribe()
    }
  }
  if (olvidar) recordar(null)
  estadoPush.value = 'inactivo'
}

export const probarPush = () => api.post('/me/push/prueba')

/** Número en el ícono de la app instalada (donde el teléfono lo permite). */
export function numeroEnIcono(n: number) {
  const nav = navigator as any
  try { n > 0 ? nav.setAppBadge?.(n) : nav.clearAppBadge?.() } catch { /* no disponible */ }
}
