<script setup lang="ts">
// Bienvenida, una sola vez por equipo: pide compartir ubicación, activar notificaciones e instalar la app. Cada permiso se pide con su botón.
import { computed, onMounted, ref, watch } from 'vue'
import { f7Sheet } from 'framework7-vue'
import Icono from '@/componentes/Icono.vue'
import { useSesion } from '@/stores/sesion'
import { useUi } from '@/stores/ui'
import { activarPush, estadoPush } from '@/utils/push'
import { eventoInstalar, instalada, instalarApp } from '@/utils/instalar'
import { esIos } from '@/utils/dispositivo'
import { useUbicacion } from '@/utils/ubicacion'

const CLAVE = 'wt.bienvenida'
const s = useSesion()
const ui = useUi()
const abierta = ref(false)
const ocupado = ref('')
const { estado: ubicacion, pedir } = useUbicacion()

const pasos = computed(() => [
  ...(s.tiene('asistencia.registrar') && s.me?.colaborador && ubicacion.value !== 'no-soportada' ? [{ k: 'ubicacion', i: 'ubicacion', t: 'Comparte tu ubicación', d: 'Solo al registrar tu entrada o tu salida.', listo: ubicacion.value === 'permitida', no: ubicacion.value === 'bloqueada', b: 'Compartir' }] : []),
  ...(['activo', 'inactivo', 'bloqueado'].includes(estadoPush.value) ? [{ k: 'push', i: 'campana', t: 'Activa las notificaciones', d: 'Respuestas a tus solicitudes y avisos importantes.', listo: estadoPush.value === 'activo', no: estadoPush.value === 'bloqueado', b: 'Activar' }] : []),
  ...(!instalada.value && (eventoInstalar.value || esIos) ? [{ k: 'instalar', i: 'instalar', t: 'Instala la app', d: esIos ? 'Toca Compartir y elige «Agregar a inicio». Así también podrás recibir notificaciones.' : 'Ábrela con un toque desde tu pantalla de inicio.', listo: false, no: false, b: esIos ? '' : 'Instalar' }] : []),
])

onMounted(() => {
  try { if (localStorage.getItem(CLAVE)) return } catch { return }
  // Espera a conocer el estado de los permisos; si ya está todo, no se muestra
  setTimeout(() => { if (pasos.value.some(p => !p.listo && !p.no)) abierta.value = true }, 1800)
})
watch(pasos, p => { if (abierta.value && !ocupado.value && p.every(x => x.listo)) setTimeout(cerrar, 700) })
function cerrar() { abierta.value = false; try { localStorage.setItem(CLAVE, '1') } catch { /* sin almacenamiento */ } }

async function hacer(k: string) {
  ocupado.value = k
  try { if (k === 'ubicacion') await pedir(); else if (k === 'push') await activarPush(s.me!.id); else await instalarApp() } catch (e) { ui.error(e) } finally { ocupado.value = '' }
}
</script>

<template>
  <f7Sheet :opened="abierta" class="hoja-permisos" backdrop swipe-to-close style="height: auto" data-prueba="bienvenida" @sheet:closed="cerrar">
    <div class="caja">
      <span class="brillo"><Icono n="destellos" :t="30" /></span>
      <h2>Deja lista tu app</h2>
      <p>Con estos permisos WOW! Time funciona completa. Puedes cambiarlos cuando quieras en Perfil.</p>
      <div v-for="x in pasos" :key="x.k" class="paso">
        <span class="ico" :class="{ listo: x.listo }"><Icono :n="x.listo ? 'check' : x.i" :t="23" :g="x.listo ? 2.8 : 1.9" /></span>
        <div class="crecer"><b>{{ x.t }}</b><small>{{ x.no ? 'Está bloqueado; en Perfil te decimos cómo activarlo.' : x.d }}</small></div>
        <button v-if="x.b && !x.listo && !x.no" class="btn btn-primario btn-ch" :disabled="!!ocupado" :data-prueba="`permiso-${x.k}`" @click="hacer(x.k)">{{ ocupado === x.k ? '…' : x.b }}</button>
      </div>
      <button class="btn btn-fantasma btn-bloque" data-prueba="bienvenida-cerrar" @click="cerrar">{{ pasos.every(x => x.listo) ? 'Listo' : 'Ahora no' }}</button>
    </div>
  </f7Sheet>
</template>

<style scoped>
.hoja-permisos { box-shadow: none !important; background: none; backdrop-filter: none !important; -webkit-backdrop-filter: none !important; }
.caja { margin: 0 10px calc(10px + env(safe-area-inset-bottom)); padding: 24px 20px 12px; border-radius: 32px; background: var(--blanco); box-shadow: 0 20px 50px rgba(5, 14, 32, .35); display: flex; flex-direction: column; gap: 14px; }
.brillo { width: 60px; height: 60px; border-radius: 20px; display: grid; place-items: center; background: var(--degradado); color: #fff; }
h2 { font-size: 23px; font-weight: 780; letter-spacing: -.02em; }
.caja > p { color: var(--texto-2); font-size: 14.5px; margin-top: -8px; }
.paso { display: flex; align-items: center; gap: 13px; }
.paso b { display: block; font-size: 15px; font-weight: 620; color: var(--titulo); }
.paso small { display: block; font-size: 13px; line-height: 1.35; color: var(--texto-3); }
.ico { width: 46px; height: 46px; border-radius: 15px; display: grid; place-items: center; background: var(--gris-100); color: var(--verde-osc); flex-shrink: 0; }
.ico.listo { background: var(--verde); color: #fff; }
</style>
