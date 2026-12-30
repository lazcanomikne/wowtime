<script setup lang="ts">
// Verificación facial (Perfil y primera checada): aviso de privacidad, registro del rostro, estado de la revisión de RH y retiro del consentimiento.
import { computed, onMounted, ref } from 'vue'
import { api } from '@/api'
import Icono from '@/componentes/Icono.vue'
import CapturaRostro, { type ResultadoRostro, type RostroCapturado } from '@/componentes/CapturaRostro.vue'
import { useUi } from '@/stores/ui'
import { MODELO_ROSTRO } from '@/utils/rostro'
import { fechaMedia } from '@/utils/formato'

interface Registro { estado: 'Pendiente' | 'Aprobado' | 'Rechazado'; estadoTexto: string; consentimientoEn: string; revisadoEn: string | null; motivoRechazo: string | null; modeloVigente: boolean; fotoUrl: string | null }
interface Mio { registro: Registro | null; requiereRostro: boolean; modelo: string; aviso: { version: string; texto: string } }

/** `checada`: se muestra al ir a checar por primera vez. */
const props = defineProps<{ checada?: boolean }>()
const emit = defineEmits<{ registrado: [] }>()
const ui = useUi()
const datos = ref<Mio | null>(null)
const acepta = ref(false)
const capturando = ref(false)

const r = computed(() => datos.value?.registro ?? null)
const color = computed(() => r.value?.estado === 'Aprobado' ? 'verde' : r.value?.estado === 'Pendiente' ? 'ambar' : 'rojo')
const rehacer = ref(false)
const puedeRegistrar = computed(() => rehacer.value || !r.value || r.value.estado === 'Rechazado' || !r.value.modeloVigente)

async function cargar() { datos.value = await api.get<Mio>('/rostro/mio') }

async function guardar(c: RostroCapturado): Promise<ResultadoRostro> {
  const fd = new FormData(); fd.append('archivo', c.foto, 'rostro.jpg')
  const foto = await api.subir<{ id: number }>('/archivos/evidencia', fd)
  await api.post('/rostro/mio', { descriptor: c.descriptor, modelo: MODELO_ROSTRO, fotoArchivoId: foto.id, aceptaAviso: acepta.value, versionAviso: datos.value!.aviso.version, vivo: c.vivo })
  return { titulo: 'Rostro registrado', detalle: 'Recursos Humanos confirmará que eres tú' }
}
async function alTerminar() {
  capturando.value = false; acepta.value = false; rehacer.value = false
  await cargar().catch(e => ui.error(e))
  emit('registrado')
}

async function retirar() {
  const ok = await ui.confirmar({
    titulo: 'Retirar consentimiento', peligro: true, aceptar: 'Retirar y borrar', cancelar: 'Volver',
    mensaje: datos.value?.requiereRostro
      ? 'Se borrarán tu patrón facial y tu foto de referencia. Tu esquema exige verificación facial: no podrás checar desde la app hasta que te registres de nuevo o RH cambie tu esquema.'
      : 'Se borrarán tu patrón facial y tu foto de referencia.'
  })
  if (!ok.ok) return
  try { await api.del('/rostro/mio'); ui.avisar('Se borraron tus datos biométricos.'); await cargar() } catch (e) { ui.error(e) }
}

onMounted(() => cargar().catch(e => ui.error(e)))
</script>

<template>
  <section id="rostro" class="tarjeta registro-facial">
    <div class="tarjeta-cabecera">
      <div class="izq"><span class="ico"><Icono n="rostro" :t="20" /></span><h2 class="titulo-tarjeta">{{ props.checada ? 'Registra tu rostro para checar' : 'Verificación facial' }}</h2></div>
      <span v-if="r" class="etiqueta" :class="color"><span class="punto" />{{ r.estadoTexto }}</span>
    </div>

    <div v-if="!datos" class="cargando"><span class="spinner" /></div>
    <template v-else>
      <p v-if="props.checada">Tu entrada y tu salida se registran con reconocimiento facial, desde el celular o la computadora. El registro se hace una sola vez y toma unos segundos.</p>
      <p v-else-if="datos.requiereRostro && !r" class="caja-aviso"><Icono n="alerta" :t="20" />Necesitas registrar tu rostro para checar desde la app.</p>

      <div v-if="r && r.estado !== 'Rechazado'" class="estado">
        <img v-if="r.fotoUrl" :src="r.fotoUrl" alt="Tu foto de referencia" class="miniatura" />
        <div>
          <p v-if="r.estado === 'Aprobado'"><b>Registro aprobado.</b> Al registrar asistencia, la app comparará tu rostro con este registro.</p>
          <p v-else><b>En revisión.</b> Recursos Humanos confirmará que la foto es tuya; te avisaremos cuando quede aprobado. Mientras tanto ya puedes checar.</p>
          <p class="muted pequeno">Consentimiento otorgado el {{ fechaMedia(r.consentimientoEn, true) }}.</p>
          <p v-if="!r.modeloVigente" class="caja-aviso">Tu registro se hizo con una versión anterior. Vuelve a registrarte.</p>
        </div>
      </div>
      <p v-if="r?.estado === 'Rechazado'" class="caja-alerta err"><Icono n="alertaCirculo" :t="20" /><span><b>Registro rechazado:</b> {{ r.motivoRechazo }}. Puedes registrarte de nuevo.</span></p>

      <template v-if="puedeRegistrar">
        <details class="aviso" :open="!props.checada">
          <summary>Aviso de privacidad de datos biométricos</summary>
          <p>{{ datos.aviso.texto }}</p>
        </details>
        <label class="casilla"><input v-model="acepta" type="checkbox" data-prueba="acepta-aviso" />Leí el aviso y otorgo mi consentimiento expreso</label>
        <div><button class="btn btn-primario" :disabled="!acepta" data-prueba="registrar-rostro" @click="capturando = true">
          <Icono n="rostro" :t="18" />Registrar mi rostro
        </button></div>
        <p class="muted pequeno">Necesitas buena luz y mirar de frente. La app te pedirá parpadear para confirmar que eres tú y no una foto.</p>
        <p v-if="props.checada" class="muted pequeno">Si prefieres no usar tu rostro, registra en la terminal de tu sucursal o pide a Recursos Humanos otro medio.</p>
      </template>

      <div v-else class="acciones">
        <button class="btn btn-contorno" @click="acepta = false; rehacer = true">Volver a registrar</button>
        <button class="btn btn-rechazar" data-prueba="retirar-rostro" @click="retirar">Retirar consentimiento</button>
      </div>
    </template>

    <CapturaRostro v-if="capturando" titulo="Registrar mi rostro" :procesar="guardar" procesando="Guardando tu patrón facial…" @terminado="alTerminar" @cancelar="capturando = false" />
  </section>
</template>

<style scoped>
.registro-facial { display: flex; flex-direction: column; gap: 14px; scroll-margin-top: calc(var(--barra-alto) + 16px); }
.ico { width: 40px; height: 40px; border-radius: 50%; display: grid; place-items: center; background: var(--verde-claro); color: var(--verde-texto); }
.cargando { display: grid; place-items: center; padding: 20px; }
.estado { display: flex; gap: 14px; align-items: flex-start; }
.estado p + p { margin-top: 6px; }
.miniatura { width: 72px; height: 72px; border-radius: 12px; object-fit: cover; flex-shrink: 0; background: var(--gris-100); }
.aviso { border: 1px solid var(--gris-200); border-radius: 10px; padding: 10px 14px; background: var(--gris-50); }
.aviso summary { font-weight: 600; cursor: pointer; color: var(--titulo); }
.aviso p { margin-top: 8px; font-size: 14px; line-height: 1.5; color: var(--texto-2); }
.acciones { display: flex; flex-wrap: wrap; gap: 10px; }
.pequeno { font-size: 13px; }
</style>
