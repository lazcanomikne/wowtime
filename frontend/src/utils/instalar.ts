// Instalación de la app en la pantalla de inicio. El navegador avisa una sola vez, al abrir: por eso se escucha aquí y no en la pantalla.
import { ref } from 'vue'
import { esInstalada } from './dispositivo'

interface EventoInstalar extends Event { prompt: () => Promise<void>; userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }> }
export const eventoInstalar = ref<EventoInstalar | null>(null)
export const instalada = ref(esInstalada())
window.addEventListener('beforeinstallprompt', e => { e.preventDefault(); eventoInstalar.value = e as EventoInstalar })
window.addEventListener('appinstalled', () => { instalada.value = true; eventoInstalar.value = null })

export async function instalarApp() {
  const e = eventoInstalar.value
  if (!e) return false
  await e.prompt()
  const ok = (await e.userChoice).outcome === 'accepted'
  if (ok) instalada.value = true
  eventoInstalar.value = null
  return ok
}
