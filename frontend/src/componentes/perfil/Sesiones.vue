<script setup lang="ts">
// Equipos con la sesión abierta: se puede cerrar cualquiera a distancia.
import { computed, onMounted, ref } from 'vue'
import Icono from '@/componentes/Icono.vue'
import { api } from '@/api'
import { useUi } from '@/stores/ui'
import { hace } from '@/utils/formato'

interface Sesion { id: string; dispositivo: string; inicio?: string; ultimoUso: string; actual: boolean; notificaciones: boolean }
const ui = useUi()
const lista = ref<Sesion[] | null>(null)
const otras = computed(() => lista.value?.filter(x => !x.actual).length ?? 0)
const cargar = async () => { try { lista.value = await api.get('/me/sesiones') } catch (e) { ui.error(e) } }
onMounted(cargar)
const icono = (d: string) => (/iPhone|Android/.test(d) ? 'celular' : 'monitor')

async function cerrar(x?: Sesion) {
  const { ok } = await ui.confirmar({ titulo: x ? `¿Cerrar la sesión en ${x.dispositivo}?` : '¿Cerrar la sesión en los demás equipos?', mensaje: 'Se pedirá de nuevo la contraseña ahí. Puede tardar hasta 15 minutos en cerrarse por completo.', aceptar: 'Cerrar sesión', peligro: true })
  if (!ok) return
  try { x ? await api.del(`/me/sesiones/${x.id}`) : await api.post('/me/sesiones/cerrar-otras'); ui.avisar('Sesión cerrada'); await cargar() } catch (e) { ui.error(e) }
}
</script>

<template>
  <div class="sesiones">
    <span v-if="!lista" class="spinner" />
    <div v-for="x in lista" :key="x.id" class="sesion" data-prueba="sesion">
      <span class="ico" :class="{ actual: x.actual }"><Icono :n="icono(x.dispositivo)" :t="20" /></span>
      <div class="crecer">
        <b>{{ x.dispositivo }}</b>
        <small><span v-if="x.actual" class="este">Este equipo</span><template v-else>Activo {{ hace(x.ultimoUso).toLowerCase() }}</template><template v-if="x.notificaciones"> · con notificaciones</template></small>
      </div>
      <button v-if="!x.actual" class="btn btn-rechazar btn-ch" @click="cerrar(x)">Cerrar</button>
    </div>
    <p v-if="lista && !lista.some(x => x.actual)" class="ayuda">Este equipo aparecerá en unos minutos, cuando se renueve tu sesión.</p>
    <button v-if="otras > 1" class="btn btn-contorno btn-bloque" data-prueba="cerrar-otras" @click="cerrar()">Cerrar en los demás equipos</button>
  </div>
</template>

<style scoped>
.sesiones { display: flex; flex-direction: column; gap: 14px; }
.sesion { display: flex; align-items: center; gap: 12px; }
.sesion b { display: block; font-size: 15px; font-weight: 600; color: var(--titulo); }
.sesion small { font-size: 13px; color: var(--texto-3); }
.este { color: var(--verde-texto); font-weight: 600; }
.ico { width: 42px; height: 42px; border-radius: 13px; display: grid; place-items: center; background: var(--gris-100); color: var(--texto-2); flex-shrink: 0; }
.ico.actual { background: var(--verde-claro); color: var(--verde-texto); }
</style>
