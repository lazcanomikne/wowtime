<script setup lang="ts">
// Hoja con todas las secciones permitidas para la persona. Las de gestión abren con su diseño de siempre.
import { computed } from 'vue'
import { useRouter } from 'vue-router'
import { f7Sheet } from 'framework7-vue'
import Icono from '@/componentes/Icono.vue'
import { useSesion } from '@/stores/sesion'
import { useMenu } from '@/layout/menu'

const abierta = defineModel<boolean>({ required: true })
const s = useSesion()
const router = useRouter()
const menu = useMenu()
interface Op { texto: string; icono: string; ruta: string }
const personales = computed<Op[]>(() => {
  const m: Op[] = []
  if (s.me?.colaborador) {
    if (s.tiene('asistencia.registrar')) m.push({ texto: 'Mi asistencia', icono: 'calendario', ruta: '/mi-asistencia' })
    if (s.tiene('solicitudes.crear')) m.push({ texto: 'Vacaciones', icono: 'palmera', ruta: '/m/vacaciones' }, { texto: 'Pedir permiso', icono: 'documento', ruta: '/solicitar-permiso' })
    if (s.tiene('expediente.propio')) m.push({ texto: 'Mi expediente', icono: 'expedientes', ruta: '/mi-expediente' })
    if (s.tiene('visitantes.registrar')) m.push({ texto: 'Mis invitados', icono: 'personaMas', ruta: '/mis-invitados' })
  }
  if (s.tiene('aprobaciones.decidir')) m.push({ texto: 'Aprobaciones', icono: 'bandeja', ruta: '/aprobaciones' })
  if (s.tiene('equipo.ver') && !s.esGestion) m.push({ texto: 'Mi equipo', icono: 'colaboradores', ruta: '/mi-equipo' })
  m.push({ texto: 'Notificaciones', icono: 'campana', ruta: '/notificaciones' })
  return m
})
const gestion = computed<Op[]>(() => {
  const ya = new Set(['/', '/mis-vacaciones', ...personales.value.map(p => p.ruta)])
  const m: Op[] = menu.value.filter(i => !ya.has(i.ruta)).map(i => ({ texto: i.texto, icono: i.icono, ruta: i.ruta }))
  return s.esGestion ? [{ texto: 'Resumen', icono: 'grafica', ruta: '/resumen' }, ...m, { texto: 'Buscar', icono: 'buscar', ruta: '/buscar' }] : m
})
function ir(r: string) { abierta.value = false; router.push(r) }
</script>

<template>
  <f7Sheet :opened="abierta" class="hoja-menu" swipe-to-close backdrop style="height: auto" @sheet:closed="abierta = false" @sheet:close="abierta = false">
    <div class="vidrio">
      <span class="asa" />
      <label v-if="s.esGestion && (s.me?.sucursales.length ?? 0) > 1" class="sucursal">
        <Icono n="ubicacion" :t="20" />
        <select :value="s.sucursalId" aria-label="Sucursal" @change="s.elegirSucursal(Number(($event.target as HTMLSelectElement).value))">
          <option v-for="x in s.me?.sucursales" :key="x.id" :value="x.id">{{ x.nombre }}</option>
        </select>
        <Icono n="abajo" :t="18" />
      </label>
      <template v-for="g in [{ t: 'Para mí', o: personales }, { t: s.esGestion ? 'Gestión' : 'Más', o: gestion }]" :key="g.t">
        <template v-if="g.o.length">
          <h2>{{ g.t }}</h2>
          <div class="opciones">
            <a v-for="o in g.o" :key="o.ruta" :href="o.ruta" class="opcion" @click.prevent="ir(o.ruta)">
              <span class="ico"><Icono :n="o.icono" :t="25" :g="1.9" /></span><span>{{ o.texto }}</span>
            </a>
          </div>
        </template>
      </template>
    </div>
  </f7Sheet>
</template>

<style scoped>
/* El vidrio va en la propia hoja: dentro de otro elemento con filtro el desenfoque no alcanza a la página */
.hoja-menu {
  left: 10px; width: calc(100% - 20px); bottom: calc(10px + env(safe-area-inset-bottom)); border-radius: 32px !important; overflow: hidden;
  background: color-mix(in srgb, var(--blanco) 76%, transparent) !important; backdrop-filter: blur(26px) saturate(180%) !important; -webkit-backdrop-filter: blur(26px) saturate(180%) !important;
  box-shadow: inset 0 0 0 .75px var(--vidrio-borde), 0 20px 50px rgba(5, 14, 32, .35) !important;
}
.vidrio { padding: 10px 14px 20px; max-height: 82dvh; overflow-y: auto; }
.asa { display: block; width: 38px; height: 5px; border-radius: 5px; background: var(--gris-400); opacity: .6; margin: 0 auto 6px; }
h2 { font-size: 13px; font-weight: 650; color: var(--texto-3); margin: 14px 8px 8px; letter-spacing: 0; }
.opciones { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px 6px; }
.opcion { display: flex; flex-direction: column; align-items: center; gap: 7px; color: var(--titulo) !important; font-size: 11.5px; font-weight: 550; text-align: center; line-height: 1.2; }
.ico { width: 56px; height: 56px; border-radius: 19px; display: grid; place-items: center; background: var(--gris-100); color: var(--verde-osc); transition: transform .15s; }
.opcion:active .ico { transform: scale(.92); }
.sucursal { display: flex; align-items: center; gap: 10px; height: 48px; padding: 0 14px; margin-top: 10px; border-radius: 16px; background: var(--gris-100); color: var(--texto-2); }
.sucursal select { flex: 1; min-width: 0; height: 100%; border: 0; background: none; appearance: none; font-size: 16px; font-weight: 600; color: var(--titulo); }
@media (orientation: landscape) { .opciones { grid-template-columns: repeat(7, minmax(0, 1fr)); } }
</style>
