import { ref } from 'vue'
import { api } from '@/api'
import { useSesion } from '@/stores/sesion'
import { useUi } from '@/stores/ui'

/** Cambio de la foto de perfil desde un <input type="file">. */
export function useFotoPerfil() {
  const s = useSesion()
  const ui = useUi()
  const subiendo = ref(false)
  async function cambiarFoto(e: Event) {
    const input = e.target as HTMLInputElement
    const a = input.files?.[0]
    input.value = ''
    if (!a) return
    if (!a.type.startsWith('image/')) { ui.avisar('Elige una imagen (JPG o PNG).', 'error'); return }
    if (a.size > 8 * 1024 * 1024) { ui.avisar('La foto no debe pesar más de 8 MB.', 'error'); return }
    const fd = new FormData()
    fd.append('archivo', a)
    subiendo.value = true
    try {
      await api.subir('/me/foto', fd)
      await s.cargar()
      ui.avisar('Foto actualizada')
    } catch (err) { ui.error(err) } finally { subiendo.value = false }
  }
  return { subiendo, cambiarFoto }
}
