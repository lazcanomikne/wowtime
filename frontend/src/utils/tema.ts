// Apariencia clara, oscura o automática (la del equipo). Se guarda en el equipo y en la cuenta.
import { computed, ref, watch } from 'vue'
import { api } from '@/api'

export type Tema = 'auto' | 'claro' | 'oscuro'
const CLAVE = 'wt.tema'
const sistema = window.matchMedia('(prefers-color-scheme: dark)')
const sistemaOscuro = ref(sistema.matches)
sistema.addEventListener('change', e => (sistemaOscuro.value = e.matches))

function leer(): Tema { try { const t = localStorage.getItem(CLAVE); return t === 'claro' || t === 'oscuro' ? t : 'auto' } catch { return 'auto' } }

export const tema = ref<Tema>(leer())
export const oscuro = computed(() => tema.value === 'oscuro' || (tema.value === 'auto' && sistemaOscuro.value))

watch(oscuro, o => {
  document.documentElement.classList.toggle('dark', o)
  document.querySelector('meta[name="theme-color"]')?.setAttribute('content', o ? '#0a101c' : '#102848')
}, { immediate: true })

export function aplicarTema(t: Tema) {
  tema.value = t
  try { localStorage.setItem(CLAVE, t) } catch { /* sin almacenamiento */ }
}

/** Cambia la apariencia y la guarda en la cuenta para los demás equipos. */
export async function elegirTema(t: Tema) {
  aplicarTema(t)
  await api.put('/me/preferencias', { tema: t })
}
