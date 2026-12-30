// Permiso de ubicación: estado en vivo y solicitud desde un toque. No se guarda ni se envía la posición aquí.
import { onBeforeUnmount, onMounted, ref } from 'vue'

export type EstadoUbicacion = 'consultando' | 'permitida' | 'por-pedir' | 'bloqueada' | 'no-soportada'
const CLAVE = 'wt.ubicacion'

export function useUbicacion() {
  const estado = ref<EstadoUbicacion>('consultando')
  const pidiendo = ref(false)
  let permiso: PermissionStatus | undefined
  const leer = () => { estado.value = permiso!.state === 'granted' ? 'permitida' : permiso!.state === 'denied' ? 'bloqueada' : 'por-pedir' }

  onMounted(async () => {
    if (!('geolocation' in navigator)) { estado.value = 'no-soportada'; return }
    try {
      permiso = await navigator.permissions.query({ name: 'geolocation' })
      permiso.addEventListener('change', leer)
      leer()
    } catch { estado.value = localStorage.getItem(CLAVE) === '1' ? 'permitida' : 'por-pedir' }
  })
  onBeforeUnmount(() => permiso?.removeEventListener('change', leer))

  function pedir() {
    pidiendo.value = true
    return new Promise<boolean>(listo => {
      const fin = (ok: boolean) => { pidiendo.value = false; listo(ok) }
      navigator.geolocation.getCurrentPosition(
        () => { estado.value = 'permitida'; try { localStorage.setItem(CLAVE, '1') } catch { /* nada */ } fin(true) },
        e => {
          if (e.code === e.PERMISSION_DENIED) { estado.value = 'bloqueada'; fin(false) }
          else { if (!permiso || permiso.state === 'granted') estado.value = 'permitida'; fin(true) } // se dio permiso, aunque el GPS no respondió
        }, { timeout: 15000, maximumAge: 600000 })
    })
  }
  return { estado, pidiendo, pedir }
}
