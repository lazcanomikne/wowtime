import { defineStore } from 'pinia'
import { ref } from 'vue'
import { api } from '@/api'
import { useSesion } from './sesion'
import { aplicarTema, type Tema } from '@/utils/tema'
import { prepararPush } from '@/utils/push'

export interface CategoriaAviso { clave: string; nombre: string; descripcion: string }

/** Preferencias de la cuenta: apariencia y avisos. Se cargan al entrar y se aplican en este equipo. */
export const usePreferencias = defineStore('preferencias', () => {
  const categorias = ref<CategoriaAviso[]>([])
  const silenciados = ref<string[]>([])

  async function cargar() {
    const s = useSesion()
    if (!s.me) return
    try {
      const p = await api.get('/me/preferencias')
      aplicarTema(p.tema as Tema)
      categorias.value = p.categorias
      silenciados.value = p.avisosSilenciados
      await prepararPush(s.me.id, p.push)
    } catch { /* sin conexión: se conserva lo guardado en el equipo */ }
  }
  async function silenciar(clave: string, silencio: boolean) {
    const antes = silenciados.value
    silenciados.value = silencio ? [...antes, clave] : antes.filter(c => c !== clave)
    try { await api.put('/me/preferencias', { avisosSilenciados: silenciados.value }) } catch (e) { silenciados.value = antes; throw e }
  }
  return { categorias, silenciados, cargar, silenciar }
})
