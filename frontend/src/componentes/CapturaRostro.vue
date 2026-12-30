<script setup lang="ts">
// Escáner facial a pantalla completa, para celular y computadora: dibuja la malla 3D real del rostro, pide parpadear (prueba de vida),
// revisa que no sea una foto o pantalla y entrega el patrón facial y una foto. No permite elegir imágenes de la galería.
// `procesar` recibe la captura y hace el trabajo (registrar o checar); el escáner sigue abierto y muestra su resultado real.
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import type { Human } from '@vladmandic/human'
import Icono from '@/componentes/Icono.vue'
import { Escaner, prepararLienzo, type Punto3 } from '@/componentes/rostro/escaner'
import { UMBRALES, cargarHuman, fotoDeVideo, motivoSinCamara } from '@/utils/rostro'

export interface RostroCapturado { descriptor: number[]; vivo: boolean; foto: Blob }
export interface ResultadoRostro { titulo: string; detalle?: string; similitud?: number | null }

const props = withDefaults(defineProps<{ titulo: string; procesar: (c: RostroCapturado) => Promise<ResultadoRostro>; procesando?: string }>(), { procesando: 'Comparando con tu registro facial…' })
const emit = defineEmits<{ terminado: []; cancelar: [] }>()

type Fase = 'cargando' | 'buscando' | 'procesando' | 'listo' | 'error' | 'tiempo'
const fase = ref<Fase>('cargando')
const error = ref('')
const resultado = ref<ResultadoRostro | null>(null)
const indicacion = ref('Coloca tu rostro en el marco')
const pasos = ref({ rostro: false, frente: false, parpadeo: false, real: false })
const lectura = ref({ puntos: 0, giro: 0, inclinacion: 0, vida: 0, hay: false })
const video = ref<HTMLVideoElement>()
const capa = ref<HTMLCanvasElement>()
const nube = ref<HTMLCanvasElement>()
const botonCerrar = ref<HTMLButtonElement>()
let flujo: MediaStream | null = null
let human: Human | null = null
let escaner: Escaner | null = null
let activo = false
let montado = true
let turno = 0
let inicio = 0
let animacion = 0
let sinRostroDesde = 0
let ojosDesde = 0
let cierre: ReturnType<typeof setTimeout>
const medida = { w: 640, h: 480 }

const LISTA = [['rostro', 'Rostro', 'rostro'], ['frente', 'De frente', 'ojo'], ['parpadeo', 'Parpadeo', 'ojo'], ['real', 'Persona real', 'escudo']] as const
const tras = computed(() => fase.value === 'procesando' || fase.value === 'listo')
const fallo = computed(() => fase.value === 'error' || fase.value === 'tiempo')
const texto = computed(() => fase.value === 'procesando' ? props.procesando : fase.value === 'listo' ? resultado.value!.titulo : indicacion.value)
const estado = computed(() => ({ cargando: 'Iniciando', buscando: 'Escaneando', procesando: 'Procesando', listo: 'Terminado', error: 'Detenido', tiempo: 'Detenido' })[fase.value])

function limpiarPasos() { pasos.value = { rostro: false, frente: false, parpadeo: false, real: false }; ojosDesde = 0 }

async function iniciar() {
  detener()
  const mio = ++turno
  activo = true
  fase.value = 'cargando'; error.value = ''; resultado.value = null
  indicacion.value = 'Coloca tu rostro en el marco'
  limpiarPasos(); sinRostroDesde = 0; escaner?.reiniciar()
  const motivo = motivoSinCamara()
  if (motivo) { fase.value = 'error'; error.value = motivo; return }
  try {
    const pc = matchMedia('(min-width: 900px)').matches
    const camara = navigator.mediaDevices.getUserMedia({ audio: false, video: { facingMode: 'user', width: { ideal: pc ? 960 : 640 }, height: { ideal: pc ? 720 : 480 } } })
    // Si se cancela mientras carga, la cámara no debe quedar encendida
    camara.then(f => { if (mio !== turno || !activo) f.getTracks().forEach(t => t.stop()); else flujo = f }, () => {})
    const [h, f] = await Promise.all([cargarHuman(), camara])
    if (mio !== turno || !activo) return
    human = h
    escaner ??= new Escaner(h.faceTriangulation, h.faceUVMap)
    const v = video.value!
    v.srcObject = f
    await new Promise<void>(ok => { if (v.readyState >= 2) ok(); else v.onloadeddata = () => ok() })
    await v.play()
    if (mio !== turno || !activo) return
    medida.w = v.videoWidth; medida.h = v.videoHeight
    fase.value = 'buscando'
    inicio = performance.now()
    requestAnimationFrame(ciclo)
  } catch (e: any) {
    if (mio !== turno || !montado) return
    detener()
    fase.value = 'error'
    error.value = e?.name === 'NotAllowedError' ? 'Permite el acceso a la cámara en la configuración del navegador y vuelve a intentar.'
      : e?.name === 'NotFoundError' ? 'No encontramos una cámara en este equipo.'
      : e?.name === 'NotReadableError' ? 'Otra aplicación está usando la cámara. Ciérrala e intenta de nuevo.'
      : 'No pudimos preparar el escáner facial. Revisa tu conexión e intenta de nuevo.'
  }
}

/** Análisis: tan rápido como lo permita el equipo. El dibujo va aparte, en `pintar`. */
async function ciclo() {
  if (!activo || fase.value !== 'buscando' || !human || !video.value) return
  const mio = turno
  const ahora = performance.now()
  if (ahora - inicio > UMBRALES.tiempoMax) { detener(); fase.value = 'tiempo'; return }
  // En celular el video gira con el teléfono
  medida.w = video.value.videoWidth || medida.w; medida.h = video.value.videoHeight || medida.h
  const r = await human.detect(video.value)
  if (!activo || mio !== turno) return
  const caras = r.face
  const p = pasos.value
  if (caras.length !== 1) {
    // Si el rostro se va, la prueba de vida empieza de nuevo: no debe servirle a otra persona o a una foto
    sinRostroDesde ||= ahora
    if (caras.length > 1 || ahora - sinRostroDesde > 400) limpiarPasos()
    escaner?.actualizar(null, 1); lectura.value.hay = false
    indicacion.value = caras.length > 1 ? 'Solo debe aparecer una persona frente a la cámara' : 'Coloca tu rostro en el marco'
    requestAnimationFrame(ciclo); return
  }
  sinRostroDesde = 0
  const cara = caras[0]
  escaner?.actualizar(cara.meshRaw as Punto3[], medida.w / medida.h)
  const ancho = cara.boxRaw[2]
  p.rostro = (cara.faceScore || cara.boxScore || 0) >= UMBRALES.confianza && ancho >= UMBRALES.tamano
  const gestos = r.gesture.map(g => g.gesture as string)
  p.frente = gestos.includes('facing center')
  const ojosCerrados = gestos.includes('blink left eye') || gestos.includes('blink right eye')
  if (ojosCerrados) ojosDesde ||= performance.now()
  else if (ojosDesde) {
    const d = performance.now() - ojosDesde
    if (d > UMBRALES.parpadeoMin && d < UMBRALES.parpadeoMax) p.parpadeo = true
    ojosDesde = 0
  }
  p.real = (cara.real ?? 0) >= UMBRALES.real && (cara.live ?? 0) >= UMBRALES.vivo
  const grados = (x?: number) => Math.round(((x ?? 0) * 180) / Math.PI) || 0
  lectura.value = { puntos: escaner?.puntos ?? 0, giro: grados(cara.rotation?.angle.yaw), inclinacion: grados(cara.rotation?.angle.pitch), vida: Math.round((cara.live ?? 0) * 100), hay: true }

  if (!p.rostro) indicacion.value = ancho < UMBRALES.tamano ? 'Acércate un poco a la cámara' : 'Busca un lugar con más luz'
  else if (!p.frente) indicacion.value = 'Mira de frente a la cámara'
  else if (!p.parpadeo) indicacion.value = 'Parpadea una vez'
  else if (!p.real || ojosCerrados || escaner!.revelado < 1) indicacion.value = 'Mantente quieto un momento…'
  else if (cara.embedding?.length) { await terminar(Array.from(cara.embedding)); return }
  requestAnimationFrame(ciclo)
}

async function terminar(descriptor: number[]) {
  try {
    const mio = turno
    const foto = await fotoDeVideo(video.value!)
    if (mio !== turno || !activo) return
    fase.value = 'procesando'
    detener()
    const r = await props.procesar({ descriptor, vivo: true, foto })
    if (!montado) return
    resultado.value = r
    fase.value = 'listo'
    cierre = setTimeout(() => emit('terminado'), 2000)
  } catch (e: any) {
    if (!montado) return
    detener(); fase.value = 'error'; error.value = e?.message ?? 'No se pudo completar la verificación. Intenta de nuevo.'
  }
}

function pintar(ahora: number) {
  animacion = requestAnimationFrame(pintar)
  if (!escaner) return
  escaner.avanzar(ahora, tras.value)
  const total = (Object.values(pasos.value).filter(Boolean).length + escaner.revelado * 2) / 6
  if (capa.value && fase.value === 'buscando') {
    const { c, W, H } = prepararLienzo(capa.value)
    escaner.sobreVideo(c, W, H, medida, total, H > W ? 0.42 : 0.5)
  }
  // En celular la nube 3D ocupa la pantalla al comparar; en computadora está siempre a un lado
  if (nube.value?.clientWidth && (tras.value || innerWidth >= 900)) {
    const { c, W, H } = prepararLienzo(nube.value)
    escaner.en3D(c, W, H, ahora)
  }
}

function detener() {
  activo = false
  flujo?.getTracks().forEach(t => t.stop())
  flujo = null
}
function cancelar() {
  // Mientras el servidor registra no se cierra: la checada podría quedar hecha sin que la persona lo sepa
  if (fase.value === 'procesando') return
  detener()
  if (fase.value === 'listo') { clearTimeout(cierre); emit('terminado') } else emit('cancelar')
}
const tecla = (e: KeyboardEvent) => { if (e.key === 'Escape') cancelar() }

onMounted(() => { iniciar(); animacion = requestAnimationFrame(pintar); window.addEventListener('keydown', tecla); botonCerrar.value?.focus({ preventScroll: true }) })
onBeforeUnmount(() => { montado = false; turno++; detener(); clearTimeout(cierre); cancelAnimationFrame(animacion); window.removeEventListener('keydown', tecla) })
</script>

<template>
  <Teleport to="body">
    <div class="captura" :class="[fase, { tras, fallo }]" role="dialog" aria-modal="true" :aria-label="props.titulo">
      <header>
        <button ref="botonCerrar" class="cerrar" aria-label="Cancelar" :disabled="fase === 'procesando'" @click="cancelar"><Icono n="x" :t="22" /></button>
        <h2>{{ props.titulo }}</h2>
        <span class="vivo"><i />{{ estado }}</span>
      </header>

      <div class="visor">
        <video ref="video" playsinline muted autoplay />
        <canvas ref="capa" class="capa" aria-hidden="true" />
        <span v-for="e in 4" :key="e" class="esquina" :class="'e' + e" aria-hidden="true" />

        <div v-if="fase === 'cargando'" class="centro">
          <span class="giro" />
          <p>Preparando el escáner facial…</p>
          <small>La primera vez descarga unos 13 MB.</small>
        </div>
        <div v-else-if="fallo" class="centro" role="alert">
          <Icono n="alerta" :t="42" />
          <p>{{ fase === 'tiempo' ? 'No pudimos verificar tu rostro a tiempo.' : error }}</p>
          <small v-if="fase === 'tiempo'">Busca buena luz, quítate lentes oscuros, gorra o cubrebocas, y mira de frente.</small>
          <button class="btn btn-primario" data-prueba="reintentar-rostro" @click="iniciar">Intentar de nuevo</button>
        </div>
      </div>

      <section class="panel">
        <div class="nube">
          <canvas ref="nube" aria-hidden="true" />
          <Transition name="sello"><span v-if="fase === 'listo'" class="sello"><Icono n="check" :t="44" :g="3" /></span></Transition>
        </div>
        <div v-if="!fallo && fase !== 'cargando'" class="mensaje">
          <p class="indicacion" aria-live="polite">{{ texto }}</p>
          <p v-if="fase === 'listo' && (resultado?.similitud != null || resultado?.detalle)" class="detalle">
            <b v-if="resultado?.similitud != null">{{ Math.round(resultado.similitud * 100) }} % de coincidencia</b>
            <span v-if="resultado?.detalle">{{ resultado.detalle }}</span>
          </p>
        </div>
        <ul v-if="!tras && !fallo" class="pasos">
          <li v-for="[k, t, i] in LISTA" :key="k" :class="{ ok: pasos[k] }"><Icono :n="pasos[k] ? 'checkCirculo' : i" :t="17" />{{ t }}</li>
        </ul>
        <dl v-if="!fallo" class="lecturas" aria-hidden="true">
          <div><dt>Puntos 3D</dt><dd>{{ lectura.hay ? lectura.puntos : '—' }}</dd></div>
          <div><dt>Giro</dt><dd>{{ lectura.hay ? lectura.giro + '°' : '—' }}</dd></div>
          <div><dt>Inclinación</dt><dd>{{ lectura.hay ? lectura.inclinacion + '°' : '—' }}</dd></div>
          <div><dt>Prueba de vida</dt><dd>{{ lectura.hay ? lectura.vida + ' %' : '—' }}</dd></div>
        </dl>
        <p class="privado"><Icono n="candado" :t="14" /><span>El análisis se hace en tu equipo; solo se envía un patrón numérico y una foto.</span></p>
      </section>
    </div>
  </Teleport>
</template>

<style scoped>
.captura { --menta: #3df5a0; position: fixed; inset: 0; z-index: 14500; background: #050c18; color: #fff; overflow: hidden; }
header { position: absolute; inset: 0 0 auto; z-index: 3; display: flex; align-items: center; gap: 12px; padding: calc(env(safe-area-inset-top, 0px) + 12px) 16px 28px; background: linear-gradient(#050c18d9, #050c1800); }
header h2 { font-size: 18px; font-weight: 650; color: #fff; flex: 1; min-width: 0; }
.cerrar { width: 44px; height: 44px; padding: 0; border: 1px solid #ffffff2b; background: #ffffff1a; color: #fff; display: grid; place-items: center; border-radius: 50%; flex-shrink: 0; }
.cerrar:disabled { opacity: .35; }
.vivo { display: inline-flex; align-items: center; gap: 7px; font-size: 13px; font-weight: 600; color: #c3d2e6; white-space: nowrap; }
.vivo i { width: 8px; height: 8px; border-radius: 50%; background: #6d7f99; }
.buscando .vivo i, .tras .vivo i { background: var(--menta); box-shadow: 0 0 10px var(--menta); }

.visor { position: absolute; inset: 0; overflow: hidden; }
video, .capa { position: absolute; inset: 0; width: 100%; height: 100%; opacity: 0; transition: opacity .45s; }
video { object-fit: cover; transform: scaleX(-1); filter: brightness(.62) saturate(.7) contrast(1.05); }
.buscando video, .buscando .capa { opacity: 1; }
.visor::after { content: ''; position: absolute; inset: 0; background: linear-gradient(transparent 58%, #050c18e6 82%); pointer-events: none; }
.esquina { position: absolute; width: 26px; height: 26px; border: 2px solid #ffffff80; z-index: 1; opacity: 0; transition: opacity .3s; }
.buscando .esquina { opacity: 1; }
.e1 { left: 20px; top: calc(env(safe-area-inset-top, 0px) + 84px); border-right: 0; border-bottom: 0; border-top-left-radius: 9px; }
.e2 { right: 20px; top: calc(env(safe-area-inset-top, 0px) + 84px); border-left: 0; border-bottom: 0; border-top-right-radius: 9px; }
.e3 { left: 20px; bottom: 278px; border-right: 0; border-top: 0; border-bottom-left-radius: 9px; }
.e4 { right: 20px; bottom: 278px; border-left: 0; border-top: 0; border-bottom-right-radius: 9px; }

.centro { position: absolute; inset: 0; z-index: 2; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 14px; padding: 24px; text-align: center; }
.centro p { font-size: 17px; font-weight: 600; max-width: 380px; line-height: 1.4; }
.centro small { color: #b9c6dc; max-width: 340px; font-size: 13.5px; }
.fallo .centro > .icono { color: #ffc46b; }
.giro { width: 46px; height: 46px; border-radius: 50%; border: 3px solid #ffffff26; border-top-color: var(--menta); animation: giro 1s linear infinite; }
@keyframes giro { to { transform: rotate(1turn); } }

.panel { position: absolute; inset: 0; z-index: 2; pointer-events: none; display: flex; flex-direction: column; justify-content: flex-end; align-items: center; gap: 14px; padding: 0 18px calc(env(safe-area-inset-bottom, 0px) + 18px); }
.nube { position: absolute; inset: 60px 0 200px; opacity: 0; transition: opacity .5s; }
.nube canvas { width: 100%; height: 100%; display: block; }
.tras .nube { opacity: 1; }
.sello { position: absolute; left: 50%; top: 47%; width: 92px; height: 92px; margin: -46px 0 0 -46px; border-radius: 50%; display: grid; place-items: center; background: #12b866; color: #fff; box-shadow: 0 0 0 12px #3df5a033, 0 0 60px #3df5a080; }
.sello-enter-active { transition: transform .45s cubic-bezier(.2, 1.4, .4, 1), opacity .25s; }
.sello-enter-from { transform: scale(.4); opacity: 0; }
.mensaje { text-align: center; }
.indicacion { font-size: 23px; font-weight: 700; letter-spacing: -.01em; line-height: 1.25; text-wrap: balance; text-shadow: 0 1px 12px #050c18; }
.detalle { display: flex; flex-direction: column; gap: 3px; margin-top: 6px; font-size: 14.5px; color: #c3d2e6; }
.detalle b { color: var(--menta); font-size: 16px; font-weight: 650; }
.pasos { display: grid; grid-template-columns: repeat(2, 146px); justify-content: center; gap: 8px; list-style: none; margin: 0; padding: 0; }
.pasos li { display: inline-flex; align-items: center; gap: 6px; font-size: 13px; padding: 6px 11px; border-radius: 999px; background: #0b182bd1; border: 1px solid #ffffff24; color: #c9d4e6; transition: color .2s, border-color .2s; }
.pasos li.ok { color: #c9ffe4; border-color: #3df5a08c; }
.lecturas { display: grid; grid-template-columns: repeat(4, auto); justify-content: space-between; width: 100%; max-width: 420px; margin: 0; }
.lecturas dt { font-size: 11.5px; color: #a3b4cd; }
.lecturas dd { margin: 1px 0 0; font-size: 15px; font-weight: 600; font-variant-numeric: tabular-nums; color: #e8fff5; }
.privado { display: flex; align-items: center; gap: 6px; font-size: 12px; line-height: 1.35; color: #a3b4cd; text-align: center; }
.privado .icono { flex-shrink: 0; }
.fallo .privado { display: none; }

/* Teléfono horizontal: los textos a la derecha, para no tapar el rostro */
@media (max-height: 520px) {
  .visor, header { right: 44%; }
  .visor::after, .esquina { display: none; }
  .panel { left: 56%; justify-content: center; padding: 16px calc(env(safe-area-inset-right, 0px) + 18px) 16px 18px; }
  .nube { inset: 0 100% 0 calc(-56 / 44 * 100%); }
  .indicacion { font-size: 20px; }
  .lecturas { grid-template-columns: 1fr 1fr; gap: 8px; }
}

/* Computadora y tableta: cámara a la izquierda y tablero con la nube 3D en vivo a la derecha */
@media (min-width: 900px) and (min-height: 521px) {
  .captura { display: grid; grid-template-columns: minmax(0, 1fr) clamp(340px, 30vw, 460px); gap: 20px; padding: 84px 24px 24px; }
  header { padding: 20px 24px; background: none; }
  header h2 { font-size: 21px; }
  .vivo { font-size: 14px; }
  .visor, .panel { position: relative; inset: auto; min-height: 0; border-radius: 22px; background: #081425; overflow: hidden; box-shadow: inset 0 0 0 1px #ffffff17; }
  .visor::after { background: radial-gradient(ellipse 50% 70% at 50% 50%, transparent 55%, #050c18b8 100%); }
  .esquina { width: 34px; height: 34px; }
  .e1, .e2 { top: 22px; } .e3, .e4 { bottom: 22px; } .e1, .e3 { left: 22px; } .e2, .e4 { right: 22px; }
  .tras .capa { opacity: .38; }
  .panel { padding: 0 26px 24px; gap: 20px; align-items: stretch; }
  .nube { position: relative; inset: auto; flex: 1; min-height: 160px; margin: 0 -26px; opacity: 1; }
  .fallo .nube { opacity: .25; }
  .mensaje { text-align: left; }
  .indicacion { font-size: 26px; }
  .pasos { grid-template-columns: 1fr 1fr; }
  .pasos li { font-size: 14px; padding: 9px 13px; }
  .lecturas { max-width: none; border-top: 1px solid #ffffff1c; padding-top: 16px; }
  .lecturas dt { font-size: 12.5px; }
  .lecturas dd { font-size: 19px; }
  .privado { text-align: left; font-size: 12.5px; }
}
@media (prefers-reduced-motion: reduce) { .sello-enter-active, video, .capa, .nube { transition: none; } .giro { animation-duration: 3s; } }
</style>
