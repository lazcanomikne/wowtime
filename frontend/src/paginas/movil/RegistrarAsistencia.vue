<script setup lang="ts">
// Registrar asistencia, en celular y computadora: geocerca, mapa y reconocimiento facial (o foto, si RH exceptuó a la persona). Exige conexión; la hora la pone el servidor.
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import Icono from '@/componentes/Icono.vue'
import Mapa from '@/componentes/Mapa.vue'
import Estado from '@/componentes/Estado.vue'
import EncabezadoMovil from '@/layout/EncabezadoMovil.vue'
import CapturaRostro, { type ResultadoRostro, type RostroCapturado } from '@/componentes/CapturaRostro.vue'
import RegistroFacial from '@/componentes/RegistroFacial.vue'
import { MODELO_ROSTRO } from '@/utils/rostro'
import { api, ErrorApi } from '@/api'
import { useUi } from '@/stores/ui'
import { esTelefono } from '@/utils/dispositivo'
import { useSesion } from '@/stores/sesion'
import { useRelojServidor } from '@/utils/reloj'
import { fechaLarga, hora } from '@/utils/formato'

const router = useRouter()
const ui = useUi()
const s = useSesion()
const { ahora, sincronizar } = useRelojServidor()
const datos = ref<any>(null)
const pos = ref<{ lat: number; lng: number; precision: number } | null>(null)
const val = ref<any>(null)
const estadoGeo = ref<'buscando' | 'ok' | 'denegado' | 'error' | 'sin-soporte'>('buscando')
const foto = ref<{ id: number; url: string } | null>(null)
const subiendo = ref(false)
const justificacion = ref('')
const enviando = ref(false)
const hecho = ref<any>(null)
const enLinea = ref(navigator.onLine)
const entradaArchivo = ref<HTMLInputElement>()
const capturando = ref(false)
const actualizarRed = () => (enLinea.value = navigator.onLine)

async function cargarJornada() {
  datos.value = await api.get('/asistencia/jornada-hoy')
  sincronizar(datos.value.horaServidor)
}
async function cargar() { await cargarJornada(); ubicar() }
function ubicar() {
  if (!('geolocation' in navigator)) { estadoGeo.value = 'sin-soporte'; return }
  estadoGeo.value = 'buscando'
  navigator.geolocation.getCurrentPosition(async p => {
    pos.value = { lat: p.coords.latitude, lng: p.coords.longitude, precision: Math.round(p.coords.accuracy) }
    estadoGeo.value = 'ok'
    try { val.value = await api.post('/asistencia/validar-ubicacion', { latitud: pos.value.lat, longitud: pos.value.lng, precision: pos.value.precision }) } catch (e) { ui.error(e) }
  }, e => { estadoGeo.value = e.code === e.PERMISSION_DENIED ? 'denegado' : 'error' }, { enableHighAccuracy: true, timeout: 15000, maximumAge: 0 })
}
onMounted(() => { cargar().catch(e => ui.error(e)); window.addEventListener('online', actualizarRed); window.addEventListener('offline', actualizarRed) })
onBeforeUnmount(() => { window.removeEventListener('online', actualizarRed); window.removeEventListener('offline', actualizarRed) })

const j = computed(() => datos.value?.jornada)
const siguiente = computed(() => datos.value?.siguiente as 'Entrada' | 'Salida' | null)
const area = computed(() => val.value?.area ?? j.value?.area)
const centro = computed<[number, number] | null>(() => area.value?.latitud ? [area.value.latitud, area.value.longitud] : null)
const fuera = computed(() => val.value && !val.value.dentro)
const requiereFoto = computed(() => !!j.value?.requiereFoto)
const requiereRostro = computed(() => !!j.value?.requiereRostro)
/** Con el registro en revisión también se puede checar; la checada queda por confirmar. */
const conRostro = computed(() => ['Aprobado', 'Pendiente'].includes(datos.value?.estadoRostro))
const sinApp = computed(() => j.value?.permiteApp === false)
const puede = computed(() => enLinea.value && !!siguiente.value && !!pos.value && !enviando.value && (!fuera.value || justificacion.value.trim().length >= 5)
  && (requiereRostro.value ? conRostro.value : (!requiereFoto.value || !!foto.value)) && !subiendo.value)

/** Un solo gesto: el escáner captura el rostro y con eso se registra la checada. El servidor decide si coincide. */
async function checarConRostro(c: RostroCapturado): Promise<ResultadoRostro> {
  const fd = new FormData(); fd.append('archivo', c.foto, 'verificacion.jpg')
  const r = await api.subir('/archivos/evidencia', fd)
  const h = await registrar(r.id, { descriptor: c.descriptor, modelo: MODELO_ROSTRO, vivo: c.vivo })
  return { titulo: h.tipo === 'Entrada' ? 'Entrada registrada' : 'Salida registrada', similitud: h.similitudRostro, detalle: h.rostroVerificado ? 'Identidad verificada' : 'RH aún debe aprobar tu registro facial' }
}
function cerrarEscaner() { capturando.value = false; if (!hecho.value) cargarJornada().catch(() => {}) }

async function elegirFoto(e: Event) {
  const f = (e.target as HTMLInputElement).files?.[0]
  if (!f) return
  subiendo.value = true
  try {
    const fd = new FormData(); fd.append('archivo', f)
    const r = await api.subir('/archivos/evidencia', fd)
    foto.value = { id: r.id, url: URL.createObjectURL(f) }
  } catch (err) { ui.error(err) } finally { subiendo.value = false; (e.target as HTMLInputElement).value = '' }
}

async function registrar(fotoArchivoId: number | null, rostro: object | null) {
  try {
    hecho.value = await api.post('/asistencia/registros', {
      tipo: siguiente.value, latitud: pos.value!.lat, longitud: pos.value!.lng, precision: pos.value!.precision,
      justificacion: justificacion.value.trim() || null, fotoArchivoId, rostro
    })
    s.cargar().catch(() => {})
    return hecho.value
  } catch (e) {
    if (e instanceof ErrorApi && e.codigo === 'fuera_de_area') val.value = { ...(val.value ?? {}), dentro: false, mensaje: e.message }
    throw e
  }
}
async function confirmar() {
  if (!puede.value) return
  if (requiereRostro.value) { capturando.value = true; return }
  enviando.value = true
  try { await registrar(foto.value?.id ?? null, null) } catch (e) { ui.error(e) } finally { enviando.value = false }
}
</script>

<template>
  <div class="reg">
    <EncabezadoMovil titulo="Registrar asistencia" atras="/" />
    <div class="cuerpo">
      <!-- Registro completado -->
      <div v-if="hecho" class="hecho">
        <span class="ok"><Icono n="check" :t="44" :g="3" /></span>
        <h2>{{ hecho.tipo === 'Entrada' ? 'Entrada registrada' : 'Salida registrada' }}</h2>
        <p class="hora-g">{{ hora(hecho.hora) }}</p>
        <Estado :v="hecho.estado" :texto="hecho.estadoTexto" />
        <p v-if="hecho.similitudRostro != null" class="sello-id" :class="{ espera: !hecho.rostroVerificado }"><Icono n="rostro" :t="20" />{{ hecho.rostroVerificado ? `Identidad verificada · ${Math.round(hecho.similitudRostro * 100)} %` : 'Rostro por confirmar: RH aún debe aprobar tu registro' }}</p>
        <p v-if="hecho.dentroGeocerca === false" class="caja-aviso">Se registró fuera del área autorizada; tu supervisor revisará la justificación.</p>
        <RouterLink to="/" class="btn btn-primario btn-g btn-bloque">Ir a inicio</RouterLink>
        <RouterLink to="/mi-asistencia" class="btn btn-contorno btn-bloque">Ver mi asistencia</RouterLink>
      </div>

      <div v-else class="partes">
        <div class="p-hora">
        <div class="reloj">
          <b>{{ hora(ahora) }}</b>
          <span>{{ fechaLarga(ahora) }}</span>
        </div>

        <div v-if="datos && !siguiente" class="caja-ok grande"><Icono n="checkCirculo" :t="24" />Ya registraste tu entrada ({{ hora(datos.entrada) }}) y tu salida ({{ hora(datos.salida) }}) hoy.</div>
        <div v-if="j?.ausencia" class="caja-aviso"><Icono n="info" :t="20" />Hoy tienes registrado: {{ j.ausencia }}.</div>
        <div v-else-if="j?.diaDescanso || j?.festivo" class="caja-aviso"><Icono n="info" :t="20" />{{ j.festivo ? `Hoy es día festivo (${j.festivo}).` : 'Hoy es tu día de descanso.' }}</div>

        </div>

        <div class="p-lugar">
        <!-- Ubicación -->
        <div class="ubic" :class="{ mal: fuera || estadoGeo === 'denegado' || estadoGeo === 'error', esperando: estadoGeo === 'buscando' }">
          <Icono :n="estadoGeo === 'denegado' ? 'candado' : 'ubicacion'" :t="30" :g="2" class="pin" />
          <div class="crecer">
            <template v-if="estadoGeo === 'buscando'"><b>Obteniendo tu ubicación…</b><span>Mantén el GPS activado</span></template>
            <template v-else-if="estadoGeo === 'denegado'"><b>Permiso de ubicación bloqueado</b><span>Actívalo en los ajustes de tu equipo. <RouterLink v-if="esTelefono" to="/perfil#ubicacion">Ver cómo</RouterLink></span></template>
            <template v-else-if="estadoGeo === 'error' || estadoGeo === 'sin-soporte'"><b>No pudimos leer tu ubicación</b><span>Revisa el GPS e intenta de nuevo.</span></template>
            <template v-else-if="fuera"><b>Fuera del área autorizada</b><span>{{ val?.mensaje }}</span></template>
            <template v-else-if="val"><b>Ubicación validada</b><span>{{ area?.nombre }}</span></template>
            <template v-else><b>Validando ubicación…</b></template>
          </div>
          <span v-if="val && !fuera" class="palomita"><Icono n="check" :t="18" :g="3" /></span>
          <button v-else-if="estadoGeo !== 'buscando' && estadoGeo !== 'ok'" class="btn btn-contorno btn-ch" @click="ubicar">Reintentar</button>
        </div>

        <!-- En celular, la primera vez va directo al registro del rostro -->
        <Mapa v-if="!(esTelefono && requiereRostro && !conRostro && siguiente)" class="mapa-reg" :centro="centro" :radio="area?.radio" :posicion="pos ? [pos.lat, pos.lng] : null" :dentro="val?.dentro ?? null" :icono="area?.tipo === 'sucursal' ? 'edificio' : 'casa'" :alto="esTelefono ? 210 : 440">
          <div v-if="val" class="globo-mapa">{{ fuera ? 'Tu ubicación está fuera del área autorizada' : 'Tu ubicación está dentro del área autorizada' }}</div>
          <button class="centrar" aria-label="Volver a leer mi ubicación" @click="ubicar"><Icono n="navegar" :t="18" /></button>
        </Mapa>

        <div v-if="fuera" class="campo">
          <label for="just">Justificación (obligatoria)</label>
          <textarea id="just" v-model="justificacion" class="entrada" rows="2" placeholder="Explica por qué registras desde otro lugar" />
          <span class="ayuda">Se generará una incidencia para que tu supervisor la revise.</span>
        </div>

        </div>

        <div class="p-accion">
        <p v-if="sinApp" class="caja-info"><Icono n="terminal" :t="20" />Tu esquema de trabajo indica registrar en la terminal o el quiosco de tu sucursal.</p>

        <!-- Reconocimiento facial: la primera vez se registra aquí mismo -->
        <template v-else-if="requiereRostro">
          <template v-if="datos && !conRostro">
            <RegistroFacial v-if="siguiente" checada @registrado="cargarJornada().catch(e => ui.error(e))" />
          </template>
          <p v-else-if="datos?.estadoRostro === 'Pendiente' && siguiente" class="caja-aviso" data-prueba="rostro-en-revision"><Icono n="rostro" :t="20" />RH está revisando tu registro facial. Ya puedes checar; quedará por confirmar hasta que lo aprueben.</p>
        </template>

        <!-- Evidencia -->
        <button v-else-if="siguiente" class="evidencia" :disabled="subiendo" @click="entradaArchivo?.click()">
          <span class="cam"><img v-if="foto" :src="foto.url" alt="Foto de evidencia" /><Icono v-else n="camara" :t="22" /></span>
          <span class="crecer">
            <b>{{ foto ? 'Foto agregada' : 'Agregar evidencia (foto)' }}</b>
            <small>{{ subiendo ? 'Subiendo…' : requiereFoto ? 'Tu política requiere una foto' : 'Solo si tu política lo requiere' }}</small>
          </span>
          <span v-if="foto" class="quitar" role="button" aria-label="Quitar foto" @click.stop="foto = null"><Icono n="x" :t="18" /></span>
          <Icono v-else n="derecha" :t="20" />
        </button>
        <input ref="entradaArchivo" type="file" accept="image/*" capture="user" hidden @change="elegirFoto" />

        <p v-if="!enLinea" class="caja-alerta sinred"><Icono n="sinRed" :t="20" />Sin conexión. Para registrar asistencia necesitas internet.</p>

        <button v-if="siguiente && !sinApp && requiereRostro && conRostro" class="escanear" :disabled="!puede" data-prueba="confirmar-registro" @click="confirmar">
          <span class="mira"><Icono n="rostro" :t="38" :g="1.6" /></span>
          <span class="crecer"><b>Registrar {{ siguiente === 'Salida' ? 'salida' : 'entrada' }}</b><small>{{ estadoGeo === 'buscando' ? 'Esperando tu ubicación…' : fuera && !puede ? 'Escribe primero la justificación' : 'Escanea tu rostro para checar' }}</small></span>
          <Icono n="flecha" :t="24" :g="2.2" />
        </button>
        <button v-else-if="siguiente && !sinApp && !requiereRostro" class="btn btn-primario btn-g btn-bloque" :disabled="!puede" data-prueba="confirmar-registro" @click="confirmar">
          <span v-if="enviando" class="spinner" style="width:18px;height:18px;border-top-color:#fff" />
          Confirmar {{ siguiente === 'Salida' ? 'salida' : 'entrada' }}
        </button>
        <p class="privacidad"><Icono n="info" :t="16" />Se registrará ubicación solo en este momento</p>
        </div>
      </div>
    </div>
    <CapturaRostro v-if="capturando" :titulo="siguiente === 'Salida' ? 'Registrar salida' : 'Registrar entrada'" :procesar="checarConRostro" @terminado="cerrarEscaner" @cancelar="cerrarEscaner" />
  </div>
</template>

<style scoped>
.reg { min-height: 100%; background: var(--fondo); }
.mapa-reg { border-radius: 24px !important; overflow: hidden; box-shadow: var(--sombra); }
.cuerpo { padding: 14px 16px 24px; display: flex; flex-direction: column; gap: 14px; max-width: 560px; margin: 0 auto; }
.reloj { text-align: center; padding: 4px 0 2px; }
.reloj b { display: block; font-size: 52px; line-height: 1.05; font-weight: 760; color: var(--titulo); letter-spacing: -.04em; font-variant-numeric: tabular-nums; }
.reloj span { font-size: 14.5px; color: var(--texto-2); }
.ubic { display: flex; align-items: center; gap: 14px; background: var(--verde-suave); border: 1px solid var(--verde-borde); border-radius: 22px; padding: 14px 16px; }
.ubic b { display: block; font-size: 15.5px; color: var(--titulo); }
.ubic span { display: block; font-size: 13.5px; color: var(--texto-2); }
.ubic .pin { color: var(--verde-osc); }
.ubic.mal { background: var(--tinte-naranja-2); border-color: var(--naranja-borde); }
.ubic.mal .pin { color: var(--naranja); }
.ubic.esperando { background: var(--gris-50); border-color: var(--gris-200); }
.ubic.esperando .pin { color: var(--texto-3); }
.ubic .palomita { width: 28px; height: 28px; border-radius: 50%; background: var(--verde); color: #fff; display: grid; place-items: center; flex-shrink: 0; }
.globo-mapa { position: absolute; left: 50%; bottom: 14px; transform: translateX(-50%); z-index: 500; background: var(--blanco); border-radius: 14px; padding: 6px 12px; font-size: 12px; color: var(--titulo); box-shadow: var(--sombra-m); text-align: center; max-width: 70%; }
.centrar { position: absolute; right: 10px; bottom: 10px; z-index: 500; width: 38px; height: 38px; border-radius: 50%; border: 0; background: var(--blanco); color: var(--verde-osc); box-shadow: var(--sombra-m); display: grid; place-items: center; }
.evidencia { display: flex; align-items: center; gap: 14px; width: 100%; background: var(--blanco); border: 1px solid var(--gris-200); border-radius: 22px; padding: 14px 16px; text-align: left; color: var(--titulo); }
.evidencia b { display: block; font-size: 14.5px; }
.evidencia small { font-size: 12.5px; color: var(--texto-3); }
.cam { width: 46px; height: 46px; border-radius: 15px; background: var(--gris-100); display: grid; place-items: center; overflow: hidden; flex-shrink: 0; }
.cam img { width: 100%; height: 100%; object-fit: cover; }
.quitar { color: var(--texto-3); }
.escanear { position: relative; overflow: hidden; display: flex; align-items: center; gap: 16px; width: 100%; padding: 18px 20px; border: 0; border-radius: 26px; text-align: left; color: #fff; background: radial-gradient(120% 160% at 0% 0%, #0f8f5b 0%, #0a5c50 42%, #0b2340 100%); box-shadow: 0 16px 34px -12px rgba(8, 60, 70, .65), inset 0 0 0 1px rgba(120, 255, 205, .22); transition: transform .15s, opacity .2s; }
.escanear:active:not(:disabled) { transform: scale(.985); }
.escanear:disabled { opacity: .55; }
.escanear b { display: block; font-size: 19.5px; font-weight: 700; letter-spacing: -.01em; }
.escanear small { font-size: 14px; color: #c9f5e3; }
.mira { position: relative; overflow: hidden; width: 62px; height: 62px; border-radius: 18px; background: rgba(0, 0, 0, .26); color: #7dffc8; display: grid; place-items: center; flex-shrink: 0; }
.escanear:not(:disabled) .mira::after { content: ''; position: absolute; left: 8px; right: 8px; top: 50%; height: 2px; border-radius: 2px; background: #d8fff0; box-shadow: 0 0 12px 3px rgba(61, 245, 160, .7); animation: haz 2.4s ease-in-out infinite alternate; }
@keyframes haz { from { transform: translateY(-21px); } to { transform: translateY(21px); } }
@media (prefers-reduced-motion: reduce) { .escanear .mira::after { animation: none; } }
.sello-id { display: inline-flex; align-items: center; gap: 8px; padding: 9px 16px; border-radius: 99px; background: var(--verde-suave); border: 1px solid var(--verde-borde); color: var(--verde-texto); font-weight: 600; font-size: 14.5px; }
.sello-id.espera { background: var(--tinte-naranja-2); border-color: var(--naranja-borde); color: var(--naranja-texto); }
.partes, .partes > div { display: flex; flex-direction: column; gap: 14px; }
.alterno { font-size: 13px; color: var(--texto-2); text-align: center; line-height: 1.45; }
@media (min-width: 1000px) {
  .cuerpo:has(.partes) { max-width: 1120px; margin: 0; padding: 0 0 24px; }
  .partes { display: grid; grid-template-columns: minmax(0, 1fr) minmax(380px, 440px); grid-template-areas: 'lugar hora' 'lugar accion'; grid-template-rows: auto 1fr; gap: 20px 28px; align-items: start; }
  .p-hora { grid-area: hora; } .p-lugar { grid-area: lugar; } .p-accion { grid-area: accion; }
  .reloj { text-align: left; } .reloj b { font-size: 64px; } .reloj span { font-size: 16px; }
}
.privacidad { display: flex; gap: 6px; align-items: center; justify-content: center; color: var(--texto-2); font-size: 13px; }
.sinred { font-size: 14px; color: var(--rojo-texto); padding: 10px 14px; }
.grande { font-weight: 500; }
.hecho { display: flex; flex-direction: column; align-items: center; gap: 14px; text-align: center; padding: 30px 6px; }
.hecho .ok { width: 86px; height: 86px; border-radius: 50%; background: var(--verde); color: #fff; display: grid; place-items: center; box-shadow: 0 0 0 10px var(--verde-claro); }
.hecho h2 { font-size: 22px; }
.hora-g { font-size: 40px; font-weight: 800; color: var(--titulo); }
</style>
