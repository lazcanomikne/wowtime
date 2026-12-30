<script setup lang="ts">
// Perfil en celular: datos, preferencias, seguridad y app. Cada tema abre en una hoja que se cierra deslizando.
import { computed, ref, watch, type Component } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { f7List, f7ListItem, f7Popup } from 'framework7-vue'
import Icono from '@/componentes/Icono.vue'
import Avatar from '@/componentes/Avatar.vue'
import RegistroFacial from '@/componentes/RegistroFacial.vue'
import Apariencia from '@/componentes/perfil/Apariencia.vue'
import Aplicacion from '@/componentes/perfil/Aplicacion.vue'
import Avisos from '@/componentes/perfil/Avisos.vue'
import Contacto from '@/componentes/perfil/Contacto.vue'
import Contrasena from '@/componentes/perfil/Contrasena.vue'
import Sesiones from '@/componentes/perfil/Sesiones.vue'
import Ubicacion from '@/componentes/perfil/Ubicacion.vue'
import { useSesion } from '@/stores/sesion'
import { verVersion } from '@/utils/dispositivo'
import { fechaMedia, num } from '@/utils/formato'
import { useFotoPerfil } from '@/utils/foto'
import { estadoPush } from '@/utils/push'
import { VERSION } from '@/utils/actualizacion'
import { useUbicacion } from '@/utils/ubicacion'

const s = useSesion()
const route = useRoute()
const router = useRouter()
const col = computed(() => s.me?.colaborador ?? null)
const archivo = ref<HTMLInputElement>()
const { subiendo, cambiarFoto } = useFotoPerfil()
const { estado: ubicacion } = useUbicacion()

const HOJAS: Record<string, { t: string; c?: Component }> = {
  datos: { t: 'Datos laborales' }, contacto: { t: 'Datos de contacto', c: Contacto }, rostro: { t: 'Verificación facial', c: RegistroFacial },
  avisos: { t: 'Notificaciones', c: Avisos }, ubicacion: { t: 'Ubicación', c: Ubicacion }, contrasena: { t: 'Contraseña', c: Contrasena }, equipos: { t: 'Equipos con tu sesión', c: Sesiones }, app: { t: 'Aplicación', c: Aplicacion },
}
const hoja = ref<string>('datos')
const abierta = ref(false)
const montada = ref(false)
function abrir(k: string) { hoja.value = k; montada.value = true; abierta.value = true }
function cerrada() { abierta.value = false; montada.value = false; if (route.hash) router.replace('/perfil') }
// Enlaces directos: /perfil#contrasena, /perfil#rostro…
watch(() => route.hash, h => { const k = h.slice(1); if (HOJAS[k]) setTimeout(() => abrir(k), 250) }, { immediate: true })

const laborales = computed(() => [
  ['Número', col.value?.numero], ['Puesto', col.value?.puesto], ['Área', col.value?.area], ['Sucursal', col.value?.sucursal],
  ['Supervisor', col.value ? col.value.supervisor?.nombre ?? 'Sin supervisor asignado' : null], ['Ingreso', col.value?.fechaIngreso ? fechaMedia(col.value.fechaIngreso, true) : null],
  ['Correo', s.me?.email], ['Rol', s.me?.rolesTexto.join(', ')],
].filter(x => x[1]))
const antiguedad = computed(() => {
  if (!col.value?.fechaIngreso) return null
  const a = new Date(col.value.fechaIngreso.slice(0, 10) + 'T00:00'); const h = new Date()
  const m = Math.max(0, (h.getFullYear() - a.getFullYear()) * 12 + h.getMonth() - a.getMonth() - (h.getDate() < a.getDate() ? 1 : 0))
  return m >= 12 ? { n: Math.floor(m / 12), t: Math.floor(m / 12) === 1 ? 'año aquí' : 'años aquí' } : { n: m, t: m === 1 ? 'mes aquí' : 'meses aquí' }
})
const textoPush = computed(() => ({ activo: 'Activadas', inactivo: 'Apagadas', bloqueado: 'Bloqueadas', instalar: 'Instala la app' } as Record<string, string>)[estadoPush.value] ?? '')
const textoUbicacion = computed(() => ({ permitida: 'Compartida', 'por-pedir': 'Sin compartir', bloqueada: 'Bloqueada' } as Record<string, string>)[ubicacion.value] ?? '')

interface Fila { k?: string; i: string; c: string; t: string; d?: string; fn?: () => void; p?: string }
const grupos = computed<{ t: string; f: Fila[] }[]>(() => [
  { t: 'Mis datos', f: [
    { k: 'datos', i: 'maletin', c: '#2f6fd6', t: 'Datos laborales' },
    ...(col.value ? [{ k: 'contacto', i: 'telefono', c: '#0a9a58', t: 'Datos de contacto' }] : []),
    ...(col.value && s.tiene('asistencia.registrar') ? [{ k: 'rostro', i: 'rostro', c: '#0b8a8a', t: 'Verificación facial' }] : []),
  ] },
  { t: 'Permisos del equipo', f: [
    { k: 'avisos', i: 'campana', c: '#dc3a42', t: 'Notificaciones', d: textoPush.value },
    { k: 'ubicacion', i: 'ubicacion', c: '#0a9a58', t: 'Ubicación', d: textoUbicacion.value },
  ] },
  { t: 'Seguridad', f: [
    { k: 'contrasena', i: 'candado', c: '#4a5a78', t: 'Cambiar contraseña' },
    { k: 'equipos', i: 'celular', c: '#4a5a78', t: 'Equipos con tu sesión' },
  ] },
  { t: 'Aplicación', f: [
    { k: 'app', i: 'instalar', c: '#c97a08', t: 'Instalar y actualizar' },
    { i: 'escritorio', c: '#2f6fd6', t: 'Ver versión de computadora', fn: () => verVersion('pc'), p: 'version-pc' },
  ] },
])
function tocar(e: Event | undefined, f: Fila) { e?.preventDefault?.(); f.fn ? f.fn() : abrir(f.k!) }
async function salir() { await s.salir(); router.push('/login') }
</script>

<template>
  <div class="perfil-m">
    <header class="cab">
      <button class="foto" :disabled="!col || subiendo" aria-label="Cambiar foto" data-prueba="cambiar-foto" @click="archivo?.click()">
        <Avatar :nombre="s.me?.nombre" :iniciales="col?.iniciales" :foto="col?.fotoUrl" :t="104" tono="verde" />
        <span v-if="col" class="camara"><span v-if="subiendo" class="spinner" /><Icono v-else n="camara" :t="18" /></span>
      </button>
      <input ref="archivo" type="file" accept="image/*" hidden @change="cambiarFoto" />
      <h1>{{ s.me?.nombre }}</h1>
      <p>{{ [col?.puesto ?? s.rolTexto, col?.sucursal].filter(Boolean).join(' · ') }}</p>
    </header>

    <div class="cuerpo">
      <div v-if="col" class="cifras">
        <RouterLink to="/m/vacaciones"><b>{{ num(s.me?.saldo?.disponibles, 1) }}</b><span>días de vacaciones</span></RouterLink>
        <RouterLink v-if="antiguedad" to="/mi-expediente"><b>{{ antiguedad.n }}</b><span>{{ antiguedad.t }}</span></RouterLink>
        <RouterLink to="/mi-asistencia"><b><Icono n="calendario" :t="25" :g="2" /></b><span>mi asistencia</span></RouterLink>
      </div>

      <button v-if="s.me?.debeCambiarPassword" class="temporal" data-prueba="aviso-temporal" @click="abrir('contrasena')"><Icono n="alerta" :t="22" /><span class="crecer"><b>Cambia tu contraseña temporal</b><small>Es necesario para seguir usando WOW! Time.</small></span><Icono n="derecha" :t="20" /></button>

      <section class="grupo"><h2>Apariencia</h2><div class="panel"><Apariencia /></div></section>

      <section v-for="g in grupos" :key="g.t" class="grupo">
        <h2>{{ g.t }}</h2>
        <f7List inset strong dividers class="lista-m">
          <f7ListItem v-for="f in g.f" :key="f.t" link="#" :title="f.t" :after="f.d" :data-prueba="f.p ?? `perfil-${f.k}`" @click="(e: Event) => tocar(e, f)">
            <template #media><span class="ico" :style="{ background: f.c }"><Icono :n="f.i" :t="19" :g="2.1" /></span></template>
          </f7ListItem>
        </f7List>
      </section>

      <button class="salir" data-prueba="cerrar-sesion" @click="salir"><Icono n="salir" :t="20" />Cerrar sesión</button>
      <p class="version">WOW! Time {{ VERSION }}</p>
    </div>

    <f7Popup :opened="abierta" swipe-to-close="to-bottom" swipe-handler=".tirador" class="hoja-perfil" @popup:closed="cerrada">
      <div class="hoja">
        <div class="tirador"><span class="asa" /><h2>{{ HOJAS[hoja].t }}</h2><button aria-label="Cerrar" data-prueba="cerrar-hoja" @click="abierta = false"><Icono n="x" :t="20" :g="2.3" /></button></div>
        <div v-if="montada" class="contenido">
          <dl v-if="hoja === 'datos'" class="panel"><div v-for="[k, v] in laborales" :key="String(k)"><dt>{{ k }}</dt><dd>{{ v }}</dd></div></dl>
          <component :is="HOJAS[hoja].c" v-else-if="hoja === 'rostro'" />
          <div v-else class="panel"><component :is="HOJAS[hoja].c" /></div>
        </div>
      </div>
    </f7Popup>
  </div>
</template>

<style scoped>
.cab { background: var(--degradado); color: #fff; text-align: center; padding: calc(26px + env(safe-area-inset-top)) 20px 62px; border-radius: 0 0 34px 34px; }
.foto { position: relative; padding: 4px; border: 0; border-radius: 50%; background: linear-gradient(140deg, #2fe28a, rgba(255, 255, 255, .5), #3b82f6); line-height: 0; }
.camara { position: absolute; right: 0; bottom: 2px; width: 36px; height: 36px; border-radius: 50%; display: grid; place-items: center; background: #fff; color: #102848; box-shadow: 0 4px 12px rgba(0, 0, 0, .3); }
.camara .spinner { width: 18px; height: 18px; }
h1 { color: #fff; font-size: 23px; font-weight: 740; margin-top: 14px; line-height: 1.2; }
.cab p { font-size: 14.5px; opacity: .85; margin-top: 4px; }
.cuerpo { padding: 0 16px; margin-top: -40px; max-width: 620px; margin-inline: auto; display: flex; flex-direction: column; gap: 22px; }
.cifras { display: grid; grid-auto-flow: column; grid-auto-columns: minmax(0, 1fr); padding: 14px 4px; border-radius: 24px; background: var(--blanco); box-shadow: var(--sombra-m); }
.cifras a { display: flex; flex-direction: column; align-items: center; text-align: center; padding: 2px 6px; color: var(--titulo); }
.cifras a + a { border-left: 1px solid var(--gris-200); }
.cifras b { height: 32px; display: grid; place-items: center; font-size: 24px; font-weight: 780; letter-spacing: -.03em; }
.cifras b .icono { color: var(--verde-osc); }
.cifras span { font-size: 12px; color: var(--texto-3); line-height: 1.25; }
.temporal { display: flex; align-items: center; gap: 12px; width: 100%; text-align: left; padding: 14px 16px; border: 0; border-radius: 20px; background: var(--ambar-claro); color: var(--ambar-texto); }
.temporal b { display: block; font-size: 15px; }
.temporal small { font-size: 13px; }
.grupo h2 { font-size: 13.5px; font-weight: 650; color: var(--texto-3); margin: 0 6px 8px; letter-spacing: 0; }
.panel { padding: 16px; border-radius: 22px; background: var(--blanco); box-shadow: var(--sombra); }
.lista-m { margin: 0 !important; --f7-list-inset-side-margin: 0px; --f7-list-item-min-height: 56px; box-shadow: var(--sombra); border-radius: 22px; }
.lista-m :deep(.item-link) { color: var(--titulo); }
.lista-m :deep(.item-title) { font-weight: 550; }
.lista-m :deep(.item-after) { font-size: 14px; }
.ico { width: 34px; height: 34px; border-radius: 11px; display: grid; place-items: center; color: #fff; }
.salir { display: flex; align-items: center; justify-content: center; gap: 9px; width: 100%; height: 54px; border: 0; border-radius: 20px; background: var(--rojo-claro); color: var(--rojo-texto); font-size: 16px; font-weight: 650; }
.version { text-align: center; font-size: 12px; color: var(--texto-3); margin-top: -8px; }
.hoja { height: 100%; display: flex; flex-direction: column; background: var(--fondo); }
.tirador { position: relative; display: flex; align-items: center; justify-content: space-between; padding: calc(22px + env(safe-area-inset-top)) 18px 12px; }
.tirador .asa { position: absolute; top: calc(8px + env(safe-area-inset-top)); left: 50%; margin-left: -19px; width: 38px; height: 5px; border-radius: 5px; background: var(--gris-300); }
.tirador h2 { font-size: 23px; font-weight: 760; letter-spacing: -.02em; }
.tirador button { width: 36px; height: 36px; padding: 0; border: 0; border-radius: 50%; display: grid; place-items: center; background: var(--gris-200); color: var(--texto-2); }
.contenido { flex: 1; overflow-y: auto; padding: 8px 16px calc(28px + env(safe-area-inset-bottom)); }
dl { margin: 0; }
dl div { display: flex; justify-content: space-between; gap: 18px; padding: 12px 0; border-bottom: 1px solid var(--gris-200); }
dl div:last-child { border: 0; padding-bottom: 0; }
dl div:first-child { padding-top: 0; }
dt { color: var(--texto-3); font-size: 14.5px; }
dd { margin: 0; text-align: right; font-weight: 600; font-size: 14.5px; color: var(--titulo); overflow-wrap: anywhere; min-width: 0; }
</style>
