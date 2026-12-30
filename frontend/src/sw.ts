/// <reference lib="webworker" />
// Service worker: app sin conexión, actualización sin reinstalar y notificaciones push.
import { clientsClaim } from 'workbox-core'
import { ExpirationPlugin } from 'workbox-expiration'
import { cleanupOutdatedCaches, createHandlerBoundToURL, precacheAndRoute, type PrecacheEntry } from 'workbox-precaching'
import { NavigationRoute, registerRoute } from 'workbox-routing'
import { CacheFirst, NetworkFirst } from 'workbox-strategies'

declare const self: ServiceWorkerGlobalScope & { __WB_MANIFEST: (PrecacheEntry | string)[] }

// La versión para celular (Framework7) solo se guarda donde se usa: la app avisa con «CELULAR» y desde ahí se mantiene al día
const CELULAR = 'wt-celular'
const todo = self.__WB_MANIFEST
const direccion = (e: PrecacheEntry | string) => (typeof e === 'string' ? e : e.url)
const esCelular = (e: PrecacheEntry | string) => /assets\/celular-/.test(direccion(e))
const deCelular = todo.filter(esCelular).map(e => new URL(direccion(e), self.location.origin).href)
async function guardarCelular() {
  const c = await caches.open(CELULAR)
  await Promise.all(deCelular.map(async u => { if (!(await c.match(u, { ignoreVary: true }))) await c.add(u) }))
}
precacheAndRoute(todo.filter(e => !esCelular(e)))
registerRoute(({ url }) => url.pathname.startsWith('/assets/celular-'), new CacheFirst({ cacheName: CELULAR, matchOptions: { ignoreVary: true } }))
cleanupOutdatedCaches()
clientsClaim()

registerRoute(new NavigationRoute(createHandlerBoundToURL('/index.html'), { denylist: [/^\/api\//] }))
// Verificación facial: librería y modelos (~13 MB), una sola descarga y solo en el equipo de quien la usa
registerRoute(({ url }) => url.pathname.startsWith('/modelos/') || /\/human\.esm-[^/]+\.js$/.test(url.pathname),
  new CacheFirst({ cacheName: 'verificacion-facial', plugins: [new ExpirationPlugin({ maxEntries: 30, maxAgeSeconds: 60 * 60 * 24 * 60 })] }))
// Últimos datos para abrir sin conexión (solo lecturas)
registerRoute(({ url, request }) => url.pathname.startsWith('/api/v1/') && request.method === 'GET' && !url.pathname.includes('/eventos/'),
  new NetworkFirst({ cacheName: 'api-lecturas', networkTimeoutSeconds: 6, plugins: [new ExpirationPlugin({ maxEntries: 300, maxAgeSeconds: 60 * 60 * 24 * 3 })] }))
registerRoute(({ url }) => url.hostname.endsWith('tile.openstreetmap.org'),
  new CacheFirst({ cacheName: 'mapa', plugins: [new ExpirationPlugin({ maxEntries: 400, maxAgeSeconds: 60 * 60 * 24 * 14 })] }))

// ───── Actualización ─────
// La versión nueva espera a que la app diga cuándo entrar (utils/actualizacion.ts) para no cortar una captura.
const MARCA = 'wt-actualizacion-v2'
self.addEventListener('install', e => e.waitUntil((async () => {
  // Quien trae instalada la versión anterior a este mecanismo no sabe avisar: ahí entra de inmediato
  if (await caches.has(CELULAR)) await guardarCelular()
  if (!(await caches.has(MARCA))) { await caches.open(MARCA); await self.skipWaiting() }
})()))
self.addEventListener('activate', e => e.waitUntil((async () => {
  if (!(await caches.has(CELULAR))) return
  const c = await caches.open(CELULAR)
  for (const r of await c.keys()) if (!deCelular.includes(r.url)) await c.delete(r) // archivos de la versión anterior
})()))
self.addEventListener('message', e => {
  if (e.data?.type === 'SKIP_WAITING') self.skipWaiting()
  if (e.data?.type === 'CELULAR') e.waitUntil(guardarCelular())
})

// ───── Notificaciones push ─────
self.addEventListener('push', e => {
  let d: { titulo?: string; mensaje?: string; enlace?: string; etiqueta?: string; sinLeer?: number } = {}
  try { d = e.data?.json() ?? {} } catch { /* aviso sin contenido */ }
  e.waitUntil(Promise.all([
    self.registration.showNotification(d.titulo ?? 'WOW! Time', {
      body: d.mensaje ?? undefined, icon: '/pwa-192x192.png', badge: '/insignia-96x96.png', tag: d.etiqueta, lang: 'es-MX', data: { enlace: d.enlace ?? '/notificaciones' },
    }),
    d.sinLeer ? (self.navigator as any).setAppBadge?.(d.sinLeer)?.catch(() => {}) : undefined,
  ]))
})

self.addEventListener('notificationclick', e => {
  e.notification.close()
  const destino = new URL(e.notification.data?.enlace ?? '/', self.location.origin)
  if (destino.origin !== self.location.origin) return
  e.waitUntil((async () => {
    const abiertas = await self.clients.matchAll({ type: 'window', includeUncontrolled: true })
    const app = abiertas.find(c => c.visibilityState === 'visible') ?? abiertas[0]
    if (!app) { await self.clients.openWindow(destino.href); return }
    await app.focus()
    app.postMessage({ tipo: 'abrir', ruta: destino.pathname + destino.search + destino.hash })
  })())
})
