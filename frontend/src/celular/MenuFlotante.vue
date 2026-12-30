<script setup lang="ts">
// Menú inferior flotante en forma de pastilla de vidrio: solo íconos, con la foto de la persona al final.
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import Icono from '@/componentes/Icono.vue'
import Avatar from '@/componentes/Avatar.vue'
import { api } from '@/api'
import { useSesion } from '@/stores/sesion'
import { useEventos } from '@/utils/usos'

const props = defineProps<{ menuAbierto: boolean }>()
const emit = defineEmits<{ menu: [] }>()
const s = useSesion()
const route = useRoute()
const router = useRouter()

interface Item { clave: string; texto: string; icono: string; ruta?: string }
const items = computed<Item[]>(() => {
  const m: Item[] = [{ clave: 'inicio', texto: 'Inicio', icono: 'inicio', ruta: '/' }]
  if (s.esRecepcion) m.push({ clave: 'asistencia', texto: 'Control de acceso', icono: 'escanear', ruta: '/control-acceso' })
  else if (s.me?.colaborador && s.tiene('asistencia.registrar')) m.push({ clave: 'asistencia', texto: 'Registrar asistencia', icono: 'rostro', ruta: '/m/asistencia' })
  if (s.me?.colaborador && s.tiene('solicitudes.crear')) m.push({ clave: 'solicitudes', texto: 'Solicitudes', icono: 'calendario', ruta: '/mis-solicitudes' })
  else if (s.tiene('aprobaciones.decidir')) m.push({ clave: 'solicitudes', texto: 'Aprobaciones', icono: 'bandeja', ruta: '/aprobaciones' })
  m.push({ clave: 'menu', texto: 'Menú', icono: 'cuadricula' }, { clave: 'perfil', texto: 'Perfil', icono: 'persona', ruta: '/perfil' })
  return m
})
const activo = computed(() => {
  if (props.menuAbierto) return 'menu'
  const t = route.path === '/control-acceso' ? 'asistencia' : (route.meta.tab as string)
  return items.value.some(i => i.clave === t) ? t : 'menu'
})

// ───── Pendientes por aprobar ─────
const porAprobar = ref(0)
async function contar() { if (s.tiene('aprobaciones.decidir')) { try { porAprobar.value = (await api.get('/aprobaciones/bandeja')).total } catch { /* sin conexión */ } } }
onMounted(contar)
useEventos(t => { if (t === 'solicitud' || t === 'notificacion') contar() })
watch(() => route.path, (_n, antes) => { if (antes === '/aprobaciones') contar() })

function ir(i: Item) {
  if (!i.ruta) { emit('menu'); return }
  if (route.path === i.ruta) document.querySelector('.pagina-cel > .page-content')?.scrollTo({ top: 0, behavior: 'smooth' })
  else router.push(i.ruta)
}

// ───── Burbuja: sigue al dedo y al soltar abre la opción donde quedó ─────
const pastilla = ref<HTMLElement>()
const arrastre = ref<number | null>(null) // posición en opciones (0…n-1) mientras se toca
const indice = computed(() => items.value.findIndex(i => i.clave === activo.value))
const posicion = computed(() => arrastre.value ?? indice.value)
let dedo = -1
let porDedo = 0
function lugarDe(e: PointerEvent) {
  const c = pastilla.value!.getBoundingClientRect()
  const ancho = (c.width - 12) / items.value.length // 6 px de margen a cada lado
  return Math.max(0, Math.min(items.value.length - 1, (e.clientX - c.left - 6) / ancho - .5))
}
function alTocar(e: PointerEvent) {
  if (e.pointerType === 'mouse' || dedo !== -1) return
  dedo = e.pointerId
  pastilla.value!.setPointerCapture(dedo)
  arrastre.value = Math.round(lugarDe(e))
}
function alMover(e: PointerEvent) { if (e.pointerId === dedo && Math.abs(e.movementX) > 0) arrastre.value = lugarDe(e) }
function alSoltar(e: PointerEvent) {
  if (e.pointerId !== dedo) return
  dedo = -1
  const c = pastilla.value!.getBoundingClientRect()
  const i = items.value[Math.round(lugarDe(e))]
  arrastre.value = null
  porDedo = Date.now()
  if (e.clientY > c.top - 50) ir(i) // si sube el dedo lejos del menú, se cancela
}
function alCancelar() { dedo = -1; arrastre.value = null }
/** Ratón, teclado y lector de pantalla. El clic que sigue a un toque ya se atendió. */
function alClic(i: Item) { if (Date.now() - porDedo > 600) ir(i) }

// ───── Se esconde al escribir ─────
const escribiendo = ref(false)
const esTexto = (t: EventTarget | null) => t instanceof HTMLElement && t.matches('textarea, input:not([type=checkbox]):not([type=radio]):not([type=file])')
const alEntrar = (e: FocusEvent) => { escribiendo.value = esTexto(e.target) }
const alSalir = () => { escribiendo.value = false }
onMounted(() => { document.addEventListener('focusin', alEntrar); document.addEventListener('focusout', alSalir) })
onBeforeUnmount(() => { document.removeEventListener('focusin', alEntrar); document.removeEventListener('focusout', alSalir) })
</script>

<template>
  <nav class="flotante" :class="{ oculta: escribiendo }" aria-label="Navegación principal">
    <div ref="pastilla" class="pastilla" :class="{ tocando: arrastre !== null }" :style="{ '--n': items.length, '--pos': posicion }" @pointerdown="alTocar" @pointermove="alMover" @pointerup="alSoltar" @pointercancel="alCancelar" @contextmenu.prevent>
      <span class="burbuja" />
      <a v-for="i in items" :key="i.clave" :href="i.ruta ?? '#'" :class="{ activa: activo === i.clave }" :aria-label="i.texto" :aria-current="activo === i.clave ? 'page' : undefined" :data-tab-cel="i.clave" draggable="false" @click.prevent="alClic(i)">
        <Avatar v-if="i.clave === 'perfil' && s.me?.colaborador" :nombre="s.me?.nombre" :iniciales="s.me.colaborador.iniciales" :foto="s.me.colaborador.fotoUrl" :t="30" class="yo" />
        <Icono v-else :n="i.icono" :t="26" :g="activo === i.clave ? 2.4 : 1.9" />
        <span v-if="i.clave === 'solicitudes' && porAprobar" class="globo">{{ porAprobar > 9 ? '9+' : porAprobar }}</span>
      </a>
    </div>
  </nav>
</template>

<style scoped>
.flotante { position: absolute; left: 0; right: 0; bottom: max(14px, calc(env(safe-area-inset-bottom) - 4px)); z-index: 600; display: flex; justify-content: center; pointer-events: none; transition: transform .32s cubic-bezier(.3, 1.2, .4, 1), visibility .32s; }
.flotante.oculta { transform: translateY(150%); visibility: hidden; }
.pastilla {
  position: relative; pointer-events: auto; display: flex; width: min(calc(var(--n) * 68px + 12px), calc(100vw - 36px)); height: 66px; padding: 6px; border-radius: 99px;
  background: var(--vidrio); backdrop-filter: blur(18px) saturate(180%); -webkit-backdrop-filter: blur(18px) saturate(180%);
  box-shadow: inset 0 0 0 .75px var(--vidrio-borde), inset 0 1.5px 1px -.5px var(--vidrio-borde), inset 0 -10px 18px -14px rgba(255, 255, 255, .6), 0 14px 36px rgba(8, 20, 44, .2), 0 2px 8px rgba(8, 20, 44, .1);
  touch-action: none; -webkit-user-select: none; user-select: none; -webkit-touch-callout: none; transition: transform .25s cubic-bezier(.3, 1.4, .5, 1);
}
html.dark .pastilla { box-shadow: inset 0 0 0 .75px var(--vidrio-borde), inset 0 1px 0 rgba(255, 255, 255, .2), 0 14px 38px rgba(0, 0, 0, .5); }
.pastilla.tocando { transform: scale(1.035); }
.burbuja { position: absolute; left: 6px; top: 6px; bottom: 6px; width: calc((100% - 12px) / var(--n)); border-radius: 99px; background: color-mix(in srgb, var(--titulo) 10%, transparent); transform: translateX(calc(var(--pos) * 100%)); transition: transform .38s cubic-bezier(.3, 1.25, .4, 1), background .2s; }
.tocando .burbuja { background: color-mix(in srgb, var(--titulo) 15%, transparent); transition-duration: .12s; }
.pastilla a { position: relative; flex: 1; min-width: 0; display: grid; place-items: center; color: var(--texto); border-radius: 99px; -webkit-tap-highlight-color: transparent; }
.pastilla a.activa { color: var(--titulo); }
.pastilla a > * { pointer-events: none; }
.pastilla a > .icono, .yo { transition: transform .3s cubic-bezier(.3, 1.6, .5, 1); }
.activa > .icono, .activa > .yo { transform: scale(1.08); }
.activa > .yo { box-shadow: 0 0 0 2px var(--titulo); }
.globo { position: absolute; top: 7px; left: calc(50% + 4px); min-width: 18px; height: 18px; padding: 0 5px; border-radius: 9px; background: #dc2f36; color: #fff; font-size: 11px; font-weight: 700; line-height: 18px; text-align: center; }
/* Sin desenfoque, o si la persona pide menos transparencia, el menú se vuelve sólido para que se lea */
@supports not ((backdrop-filter: blur(1px)) or (-webkit-backdrop-filter: blur(1px))) { .pastilla { background: var(--blanco); } }
@media (prefers-reduced-transparency: reduce) { .pastilla { background: var(--blanco); backdrop-filter: none; -webkit-backdrop-filter: none; } }
@media (prefers-reduced-motion: reduce) { .burbuja, .pastilla, .flotante { transition: none; } }
</style>
