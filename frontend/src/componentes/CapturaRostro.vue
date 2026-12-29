<script setup lang="ts">
// Cámara a pantalla completa para la verificación facial: guía con un óvalo, pide parpadear (prueba de vida),
// revisa que no sea una foto o pantalla y entrega el patrón facial y una foto. No permite elegir imágenes de la galería.
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import type { Human } from '@vladmandic/human'
import Icono from '@/componentes/Icono.vue'
import { UMBRALES, cargarHuman, fotoDeVideo, motivoSinCamara } from '@/utils/rostro'

export interface RostroCapturado { descriptor: number[]; vivo: boolean; foto: Blob }

const props = defineProps<{ titulo: string }>()
const emit = defineEmits<{ capturado: [RostroCapturado]; cancelar: [] }>()

type Fase = 'cargando' | 'camara' | 'buscando' | 'listo' | 'error' | 'tiempo'
const fase = ref<Fase>('cargando')
const error = ref('')
const indicacion = ref('Coloca tu rostro dentro del óvalo')
const pasos = ref({ rostro: false, frente: false, parpadeo: false, real: false })
const video = ref<HTMLVideoElement>()
let flujo: MediaStream | null = null
let human: Human | null = null
let activo = true
let inicio = 0
const parpadeo = { inicio: 0, fin: 0 }

const progreso = computed(() => Object.values(pasos.value).filter(Boolean).length)

async function iniciar() {
  activo = true
  fase.value = 'cargando'; error.value = ''
  pasos.value = { rostro: false, frente: false, parpadeo: false, real: false }
  parpadeo.inicio = 0; parpadeo.fin = 0
  const motivo = motivoSinCamara()
  if (motivo) { fase.value = 'error'; error.value = motivo; return }
  try {
    const [h, f] = await Promise.all([
      cargarHuman(),
      navigator.mediaDevices.getUserMedia({ audio: false, video: { facingMode: 'user', width: { ideal: 640 }, height: { ideal: 480 } } })
    ])
    human = h; flujo = f
    if (!activo) { detener(); return }
    fase.value = 'camara'
    const v = video.value!
    v.srcObject = f
    await new Promise<void>(ok => { if (v.readyState >= 2) ok(); else v.onloadeddata = () => ok() })
    await v.play()
    fase.value = 'buscando'
    inicio = performance.now()
    requestAnimationFrame(ciclo)
  } catch (e: any) {
    fase.value = 'error'
    error.value = e?.name === 'NotAllowedError' ? 'Permite el acceso a la cámara en la configuración del navegador y vuelve a intentar.'
      : e?.name === 'NotFoundError' ? 'No encontramos una cámara frontal en este dispositivo.'
      : e?.name === 'NotReadableError' ? 'Otra aplicación está usando la cámara. Ciérrala e intenta de nuevo.'
      : 'No pudimos preparar la verificación facial. Revisa tu conexión e intenta de nuevo.'
  }
}

async function ciclo() {
  if (!activo || fase.value !== 'buscando' || !human || !video.value) return
  if (performance.now() - inicio > UMBRALES.tiempoMax) { fase.value = 'tiempo'; return }
  const r = await human.detect(video.value)
  if (!activo) return
  const caras = r.face
  const p = pasos.value
  if (caras.length !== 1) {
    p.rostro = false
    indicacion.value = caras.length > 1 ? 'Solo debe aparecer una persona frente a la cámara' : 'Coloca tu rostro dentro del óvalo'
    requestAnimationFrame(ciclo); return
  }
  const cara = caras[0]
  const ancho = cara.boxRaw[2]
  p.rostro = (cara.faceScore || cara.boxScore || 0) >= UMBRALES.confianza && ancho >= UMBRALES.tamano
  const gestos = r.gesture.map(g => g.gesture as string)
  p.frente = gestos.includes('facing center')
  const ojosCerrados = gestos.includes('blink left eye') || gestos.includes('blink right eye')
  if (ojosCerrados && parpadeo.inicio === 0) parpadeo.inicio = performance.now()
  if (parpadeo.inicio > 0 && !ojosCerrados) {
    const d = performance.now() - parpadeo.inicio
    if (d > UMBRALES.parpadeoMin && d < UMBRALES.parpadeoMax) p.parpadeo = true
    parpadeo.inicio = 0
  }
  p.real = (cara.real ?? 0) >= UMBRALES.real && (cara.live ?? 0) >= UMBRALES.vivo

  if (!p.rostro) indicacion.value = ancho < UMBRALES.tamano ? 'Acércate un poco a la cámara' : 'Busca un lugar con más luz'
  else if (!p.frente) indicacion.value = 'Mira de frente a la cámara'
  else if (!p.parpadeo) indicacion.value = 'Parpadea una vez'
  else if (!p.real) indicacion.value = 'Mantente quieto un momento…'
  else if (cara.embedding?.length) {
    fase.value = 'listo'
    indicacion.value = '¡Listo!'
    try {
      const foto = await fotoDeVideo(video.value)
      const descriptor = Array.from(cara.embedding)
      detener()
      emit('capturado', { descriptor, vivo: true, foto })
    } catch (e: any) { fase.value = 'error'; error.value = e?.message ?? 'No se pudo tomar la foto.' }
    return
  }
  requestAnimationFrame(ciclo)
}

function detener() {
  activo = false
  flujo?.getTracks().forEach(t => t.stop())
  flujo = null
}
function cancelar() { detener(); emit('cancelar') }

onMounted(iniciar)
onBeforeUnmount(detener)
</script>

<template>
  <Teleport to="body">
    <div class="captura" role="dialog" aria-modal="true" :aria-label="props.titulo">
      <header>
        <button class="cerrar" aria-label="Cancelar" @click="cancelar"><Icono n="x" :t="24" /></button>
        <h2>{{ props.titulo }}</h2>
      </header>

      <div class="visor">
        <video ref="video" playsinline muted autoplay :class="{ oculto: fase === 'cargando' || fase === 'error' }" />
        <div class="ovalo" :class="{ listo: fase === 'listo', avanza: fase !== 'listo' && progreso >= 2 }" aria-hidden="true" />

        <div v-if="fase === 'cargando'" class="centro">
          <span class="spinner" style="width: 34px; height: 34px; border-top-color: #fff" />
          <p>Preparando la verificación facial…</p>
          <small>La primera vez descarga unos 13 MB.</small>
        </div>
        <div v-else-if="fase === 'error' || fase === 'tiempo'" class="centro">
          <Icono n="alerta" :t="40" />
          <p>{{ fase === 'tiempo' ? 'No pudimos verificar tu rostro a tiempo.' : error }}</p>
          <small v-if="fase === 'tiempo'">Busca buena luz, quítate lentes oscuros, gorra o cubrebocas, y mira de frente.</small>
          <button class="btn btn-primario" @click="iniciar">Intentar de nuevo</button>
        </div>
      </div>

      <footer v-if="fase === 'buscando' || fase === 'listo' || fase === 'camara'">
        <p class="indicacion" aria-live="polite">{{ indicacion }}</p>
        <ul class="pasos">
          <li :class="{ ok: pasos.rostro }"><Icono :n="pasos.rostro ? 'checkCirculo' : 'rostro'" :t="18" />Rostro</li>
          <li :class="{ ok: pasos.frente }"><Icono :n="pasos.frente ? 'checkCirculo' : 'ojo'" :t="18" />De frente</li>
          <li :class="{ ok: pasos.parpadeo }"><Icono :n="pasos.parpadeo ? 'checkCirculo' : 'ojo'" :t="18" />Parpadeo</li>
          <li :class="{ ok: pasos.real }"><Icono :n="pasos.real ? 'checkCirculo' : 'escudo'" :t="18" />Persona real</li>
        </ul>
        <p class="privado"><Icono n="candado" :t="14" />El análisis se hace en tu teléfono; solo se envía un patrón numérico y una foto.</p>
      </footer>
    </div>
  </Teleport>
</template>

<style scoped>
.captura { position: fixed; inset: 0; z-index: 3000; background: #081428; color: #fff; display: flex; flex-direction: column; }
header { display: flex; align-items: center; gap: 8px; padding: calc(env(safe-area-inset-top, 0px) + 10px) 12px 10px; }
header h2 { font-size: 18px; font-weight: 700; color: #fff; }
.cerrar { width: 44px; height: 44px; border: 0; background: transparent; color: #fff; display: grid; place-items: center; border-radius: 50%; }
.visor { position: relative; flex: 1; min-height: 0; overflow: hidden; }
video { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; transform: scaleX(-1); }
video.oculto { visibility: hidden; }
.ovalo { position: absolute; left: 50%; top: 46%; width: min(62%, 300px); aspect-ratio: 3 / 4; transform: translate(-50%, -50%); border-radius: 50%;
  border: 3px solid #fff; box-shadow: 0 0 0 200vmax rgba(8, 20, 40, .62); pointer-events: none; transition: border-color .2s; }
.ovalo.avanza { border-color: #86efac; }
.ovalo.listo { border-color: #16a34a; }
.centro { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 12px; padding: 24px; text-align: center; }
.centro p { font-size: 16px; font-weight: 600; max-width: 360px; }
.centro small { color: #b9c6dc; max-width: 340px; }
footer { padding: 14px 16px calc(env(safe-area-inset-bottom, 0px) + 16px); display: flex; flex-direction: column; gap: 12px; align-items: center; }
.indicacion { font-size: 19px; font-weight: 700; text-align: center; min-height: 26px; }
.pasos { display: flex; flex-wrap: wrap; justify-content: center; gap: 8px; list-style: none; margin: 0; padding: 0; }
.pasos li { display: inline-flex; align-items: center; gap: 5px; font-size: 13px; padding: 5px 10px; border-radius: 999px; background: rgba(255,255,255,.1); color: #c9d4e6; }
.pasos li.ok { background: rgba(22,163,74,.25); color: #bbf7d0; }
.privado { display: flex; align-items: center; gap: 6px; font-size: 12px; color: #9fb0cb; text-align: center; }
</style>
