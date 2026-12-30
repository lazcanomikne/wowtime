<script setup lang="ts">
// Ficha → Datos laborales → Verificación facial (RH): ver la foto de referencia, aprobar, rechazar o eliminar el registro.
import { computed, onMounted, ref } from 'vue'
import Icono from '@/componentes/Icono.vue'
import { api } from '@/api'
import { useUi } from '@/stores/ui'
import { fechaMedia } from '@/utils/formato'

interface Registro { estado: 'Pendiente' | 'Aprobado' | 'Rechazado'; estadoTexto: string; consentimientoEn: string; revisadoEn: string | null; motivoRechazo: string | null; modeloVigente: boolean; fotoUrl: string | null }
interface Datos { registro: Registro | null; requiereRostro: boolean; puedeRevisar: boolean }

const props = defineProps<{ id: number }>()
const ui = useUi()
const d = ref<Datos | null>(null)
const ocupado = ref(false)
const r = computed(() => d.value?.registro ?? null)
const color = computed(() => r.value?.estado === 'Aprobado' ? 'verde' : r.value?.estado === 'Pendiente' ? 'ambar' : 'rojo')

async function cargar() { d.value = await api.get<Datos>(`/colaboradores/${props.id}/rostro`) }
async function accion(f: () => Promise<unknown>, aviso: string) {
  ocupado.value = true
  try { await f(); ui.avisar(aviso); await cargar() } catch (e) { ui.error(e) } finally { ocupado.value = false }
}
const aprobar = () => accion(() => api.post(`/colaboradores/${props.id}/rostro/aprobar`), 'Registro facial aprobado.')
async function rechazar() {
  const c = await ui.confirmar({ titulo: 'Rechazar registro facial', aceptar: 'Rechazar', peligro: true, pedirTexto: { etiqueta: 'Motivo', obligatorio: true, placeholder: 'Ej. la foto no corresponde a la persona' } })
  if (c.ok) await accion(() => api.post(`/colaboradores/${props.id}/rostro/rechazar`, { motivo: c.texto }), 'Registro facial rechazado.')
}
async function eliminar() {
  const c = await ui.confirmar({ titulo: 'Eliminar registro facial', mensaje: 'Se borrarán el patrón facial y la foto de referencia. El colaborador tendrá que registrarse de nuevo.', aceptar: 'Eliminar', peligro: true })
  if (c.ok) await accion(() => api.del(`/colaboradores/${props.id}/rostro`), 'Registro facial eliminado.')
}
onMounted(() => cargar().catch(e => ui.error(e)))
</script>

<template>
  <section id="rostro" class="tarjeta rostro">
    <div class="tarjeta-cabecera">
      <div class="izq"><Icono n="rostro" :t="26" /><div><h2 class="titulo-tarjeta">Verificación facial</h2><p class="subtitulo-tarjeta">{{ d?.requiereRostro ? 'Checa con su rostro desde la app, en celular o computadora.' : 'RH le permite checar desde la app sin verificar su rostro.' }}</p></div></div>
      <span v-if="r" class="etiqueta" :class="color"><span class="punto" />{{ r.estadoTexto }}</span>
    </div>
    <div v-if="!d" class="esqueleto" style="height: 64px" />
    <p v-else-if="!r" class="vacio">Aún no registra su rostro. Lo hace desde su perfil en la app, aceptando el aviso de privacidad.</p>
    <div v-else class="cuerpo">
      <img v-if="r.fotoUrl" :src="r.fotoUrl" alt="Foto de referencia del registro facial" class="foto" />
      <div class="crecer">
        <p class="muted pequeno">Consentimiento otorgado el {{ fechaMedia(r.consentimientoEn, true) }}<template v-if="r.revisadoEn"> · revisado el {{ fechaMedia(r.revisadoEn, true) }}</template></p>
        <p v-if="r.estado === 'Rechazado'" class="pequeno">Motivo: {{ r.motivoRechazo }}</p>
        <p v-if="r.estado === 'Pendiente'" class="pequeno">Confirma que la foto es de esta persona. Ya puede checar; sus checadas quedan por confirmar hasta que apruebes, y como no verificadas si rechazas.</p>
        <p v-if="r.estado === 'Pendiente' && !d.puedeRevisar" class="caja-aviso pequeno">No puedes revisar tu propio registro; debe hacerlo otra persona de RH.</p>
        <div class="acciones">
          <template v-if="r.estado === 'Pendiente' && d.puedeRevisar">
            <button class="btn btn-primario btn-ch" :disabled="ocupado" data-prueba="aprobar-rostro" @click="aprobar"><Icono n="check" :t="16" />Aprobar</button>
            <button class="btn btn-rechazar btn-ch" :disabled="ocupado" @click="rechazar">Rechazar</button>
          </template>
          <button v-if="r.estado !== 'Rechazado'" class="btn btn-contorno btn-ch" :disabled="ocupado" @click="eliminar"><Icono n="basura" :t="16" />Eliminar registro</button>
        </div>
      </div>
    </div>
  </section>
</template>

<style scoped>
.cuerpo { display: flex; gap: 16px; align-items: flex-start; }
.foto { width: 120px; height: 120px; border-radius: 12px; object-fit: cover; background: var(--gris-100); flex-shrink: 0; }
.cuerpo p + p { margin-top: 6px; }
.acciones { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 12px; }
.pequeno { font-size: 13.5px; }
.vacio { color: var(--texto-3); }
@media (max-width: 520px) { .cuerpo { flex-direction: column; } .foto { width: 100%; height: auto; aspect-ratio: 1; max-width: 240px; } }
</style>
