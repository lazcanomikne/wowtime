<script setup lang="ts">
// Inicio en celular: saludo, jornada con botón de registro, accesos rápidos, saldo y pendientes.
import { computed, onMounted, ref } from 'vue'
import Icono from '@/componentes/Icono.vue'
import Avatar from '@/componentes/Avatar.vue'
import Campana from '@/layout/Campana.vue'
import { api } from '@/api'
import { useSesion } from '@/stores/sesion'
import { useRelojServidor } from '@/utils/reloj'
import { fechaLarga, fechaMedia, hora, num, primerNombre, saludo } from '@/utils/formato'

const s = useSesion()
const jornada = ref<any>(null)
const porAprobar = ref(0)
const { ahora, sincronizar } = useRelojServidor()

async function cargar() {
  // RH y administración pueden no tener ficha de colaborador: no checan
  if (s.me?.colaborador && s.tiene('asistencia.registrar')) { try { jornada.value = await api.get('/asistencia/jornada-hoy'); sincronizar(jornada.value.horaServidor) } catch { /* sin conexión: se muestran los últimos datos de la caché */ } }
  if (s.tiene('aprobaciones.decidir')) { try { porAprobar.value = (await api.get('/aprobaciones/bandeja')).total } catch { /* nada */ } }
  s.cargar().catch(() => {})
}
onMounted(cargar)

const nombre = computed(() => primerNombre(s.me?.colaborador?.nombres ?? s.me?.nombre))
const j = computed(() => jornada.value?.jornada)
const siguiente = computed(() => jornada.value?.siguiente as 'Entrada' | 'Salida' | null | undefined)
const lugar = computed(() => {
  if (!j.value) return ''
  if (j.value.ausencia) return j.value.ausencia
  if (j.value.festivo) return `Día festivo · ${j.value.festivo}`
  return j.value.modalidad === 'HomeOffice' ? 'Home office' : j.value.lugar
})
const turno = computed(() => (j.value?.horaEntrada && !j.value.ausencia ? `${hora(j.value.horaEntrada)} – ${hora(j.value.horaSalida)}` : ''))
const estadoOk = computed(() => !jornada.value?.estadoEntrada || jornada.value.estadoEntrada === 'EnHorario')

/** Minutos del día a partir de una hora "HH:mm" o una fecha con hora. */
const minutos = (v?: string | null) => { const m = v && /(\d{2}):(\d{2})/.exec(v); return m ? Number(m[1]) * 60 + Number(m[2]) : null }
const avance = computed(() => {
  const a = minutos(jornada.value?.entrada); const b = minutos(j.value?.horaSalida)
  if (siguiente.value !== 'Salida' || a === null || b === null || b <= a) return null
  const n = ahora.value.getHours() * 60 + ahora.value.getMinutes()
  const llevas = Math.max(0, n - a)
  return { pct: Math.min(100, Math.round((llevas / (b - a)) * 100)), texto: `Llevas ${Math.floor(llevas / 60)} h ${llevas % 60} min`, fin: `Sales a las ${hora(j.value.horaSalida)}` }
})

const accesos = computed(() => {
  const m: { t: string; i: string; r: string }[] = []
  if (s.me?.colaborador && s.tiene('solicitudes.crear')) m.push({ t: 'Vacaciones', i: 'palmera', r: '/m/vacaciones' }, { t: 'Permiso', i: 'documento', r: '/solicitar-permiso' })
  if (s.esRecepcion) m.push({ t: 'Acceso', i: 'escanear', r: '/control-acceso' })
  if (s.esGestion) m.push({ t: 'Resumen', i: 'grafica', r: '/resumen' })
  if (s.me?.colaborador && s.tiene('visitantes.registrar')) m.push({ t: 'Invitado', i: 'personaMas', r: '/m/invitado' })
  if (s.tiene('equipo.ver') && !s.esGestion) m.push({ t: 'Mi equipo', i: 'colaboradores', r: '/mi-equipo' })
  if (m.length < 4 && s.me?.colaborador && s.tiene('expediente.propio')) m.push({ t: 'Expediente', i: 'expedientes', r: '/mi-expediente' })
  return m.slice(0, 4)
})
</script>

<template>
  <div class="inicio-m">
    <header class="cab">
      <div class="fila-entre">
        <RouterLink to="/perfil" class="quien" aria-label="Perfil">
          <Avatar :nombre="s.me?.nombre" :iniciales="s.me?.colaborador?.iniciales" :foto="s.me?.colaborador?.fotoUrl" :t="46" tono="verde" />
          <span><small>{{ saludo(ahora) }}</small><h1>{{ nombre }}</h1></span>
        </RouterLink>
        <Campana claro class="timbre" />
      </div>
      <div class="reloj">
        <b>{{ hora(ahora) }}</b>
        <span>{{ fechaLarga(ahora) }}</span>
      </div>
      <div v-if="j" class="lugar">
        <Icono :n="j.modalidad === 'HomeOffice' ? 'hogar' : 'edificio'" :t="17" />{{ lugar }}<template v-if="turno"><i />{{ turno }}</template>
      </div>
    </header>

    <div class="cuerpo">
      <RouterLink v-if="siguiente" to="/m/asistencia" class="registrar" :class="{ salida: siguiente === 'Salida' }" data-prueba="boton-registrar">
        <span class="fila-entre">
          <span class="aro"><Icono :n="j?.requiereRostro ? 'rostro' : siguiente === 'Entrada' ? 'reloj' : 'salir'" :t="28" :g="2" /></span>
          <span class="crecer"><b>Registrar {{ siguiente === 'Entrada' ? 'entrada' : 'salida' }}</b><small>{{ siguiente === 'Entrada' ? j?.requiereRostro ? 'Toca para escanear tu rostro' : 'Toca para checar con tu ubicación' : `Entraste a las ${hora(jornada.entrada)}` }}</small></span>
          <span class="ir"><Icono n="flecha" :t="22" :g="2.4" /></span>
        </span>
        <span v-if="avance" class="avance"><span class="riel"><span :style="{ width: avance.pct + '%' }" /></span><span class="fila-entre"><small>{{ avance.texto }}</small><small>{{ avance.fin }}</small></span></span>
      </RouterLink>
      <RouterLink v-else-if="jornada" to="/mi-asistencia" class="registrar hecho">
        <span class="fila-entre">
          <span class="aro"><Icono n="check" :t="28" :g="2.6" /></span>
          <span class="crecer"><b>Jornada concluida</b><small>{{ hora(jornada.entrada) }} – {{ hora(jornada.salida) }}</small></span>
          <Icono n="derecha" :t="22" />
        </span>
      </RouterLink>

      <RouterLink v-if="porAprobar" to="/aprobaciones" class="pendientes">
        <span class="num">{{ porAprobar }}</span>
        <span class="crecer"><b>{{ porAprobar === 1 ? 'Solicitud por aprobar' : 'Solicitudes por aprobar' }}</b><small>Tu equipo espera tu respuesta</small></span>
        <Icono n="derecha" :t="20" />
      </RouterLink>

      <nav class="accesos" aria-label="Accesos rápidos">
        <RouterLink v-for="a in accesos" :key="a.r" :to="a.r"><span class="ico"><Icono :n="a.i" :t="27" :g="1.8" /></span>{{ a.t }}</RouterLink>
      </nav>

      <div v-if="s.me?.colaborador" class="dos">
        <RouterLink v-if="s.me?.saldo" to="/m/vacaciones" class="dato">
          <span class="fila-entre"><span>Vacaciones</span><Icono n="palmera" :t="20" class="verde" /></span>
          <b>{{ num(s.me.saldo.disponibles, 1) }}</b>
          <small>días disponibles</small>
          <small v-if="s.me.saldo.porVencer > 0 && s.me.saldo.fechaLimiteProxima" class="vence">{{ num(s.me.saldo.porVencer, 1) }} vencen el {{ fechaMedia(s.me.saldo.fechaLimiteProxima) }}</small>
        </RouterLink>
        <RouterLink to="/mi-asistencia" class="dato">
          <span class="fila-entre"><span>Asistencia de hoy</span><span class="luz" :class="estadoOk ? 'ok' : 'warn'" /></span>
          <b class="txt">{{ jornada?.estado ?? '—' }}</b>
          <small>{{ jornada?.mensaje ?? '' }}</small>
        </RouterLink>
      </div>
    </div>
  </div>
</template>

<style scoped>
.inicio-m { min-height: 100%; }
.cab { position: relative; background: var(--degradado); color: #fff; padding: calc(14px + env(safe-area-inset-top)) 18px 74px; border-radius: 0 0 34px 34px; }
.quien { display: flex; align-items: center; gap: 12px; color: #fff !important; min-width: 0; }
.quien small { display: block; font-size: 13.5px; opacity: .8; line-height: 1.2; }
h1 { color: #fff; font-size: 21px; font-weight: 700; line-height: 1.2; }
.timbre :deep(.btn-campana) { background: rgba(255, 255, 255, .13); border: 1px solid rgba(255, 255, 255, .16); }
.timbre :deep(.contador) { border-color: #17405a; }
.reloj { margin-top: 26px; text-align: center; }
.reloj b { display: block; font-size: clamp(48px, 15.5vw, 66px); font-weight: 750; line-height: 1; letter-spacing: -.045em; font-variant-numeric: tabular-nums; }
.reloj span { display: block; margin-top: 8px; font-size: 15px; opacity: .85; }
.lugar { display: flex; align-items: center; justify-content: center; gap: 7px; margin: 14px auto 0; width: fit-content; max-width: 100%; padding: 7px 14px; border-radius: 99px; background: rgba(255, 255, 255, .12); border: 1px solid rgba(255, 255, 255, .13); font-size: 13.5px; font-weight: 550; }
.lugar i { width: 4px; height: 4px; border-radius: 50%; background: currentColor; opacity: .6; }
.cuerpo { padding: 0 16px; margin-top: -48px; display: flex; flex-direction: column; gap: 16px; max-width: 620px; margin-inline: auto; position: relative; }
.registrar { display: block; padding: 18px; border-radius: 26px; color: #fff !important; background: linear-gradient(135deg, #12b45c, #068a49); box-shadow: 0 16px 34px -10px rgba(6, 138, 73, .6), inset 0 1px 0 rgba(255, 255, 255, .3); transition: transform .15s; }
.registrar:active { transform: scale(.98); }
.registrar .fila-entre { gap: 14px; }
.registrar b { display: block; font-size: 19px; font-weight: 700; letter-spacing: -.01em; }
.registrar small { font-size: 13.5px; opacity: .9; }
.registrar.salida { background: linear-gradient(135deg, #2b6fdb, #1b4aa6); box-shadow: 0 16px 34px -10px rgba(27, 74, 166, .6), inset 0 1px 0 rgba(255, 255, 255, .3); }
.registrar.hecho { color: var(--titulo) !important; background: var(--blanco); box-shadow: var(--sombra-m); }
.aro { width: 54px; height: 54px; border-radius: 50%; display: grid; place-items: center; background: rgba(255, 255, 255, .2); flex-shrink: 0; }
.hecho .aro { background: var(--verde); color: #fff; }
.ir { width: 42px; height: 42px; border-radius: 50%; display: grid; place-items: center; background: #fff; color: #078a4a; flex-shrink: 0; }
.salida .ir { color: #1b4aa6; }
.avance { display: block; margin-top: 16px; }
.riel { display: block; height: 7px; border-radius: 9px; background: rgba(255, 255, 255, .24); overflow: hidden; margin-bottom: 7px; }
.riel span { display: block; height: 100%; border-radius: 9px; background: #fff; transition: width .5s; }
.pendientes { display: flex; align-items: center; gap: 14px; padding: 14px 16px; border-radius: 22px; background: var(--ambar-claro); color: var(--ambar-texto) !important; }
.pendientes .num { min-width: 40px; height: 40px; padding: 0 8px; border-radius: 14px; display: grid; place-items: center; background: #f0a21c; color: #2b1c00; font-size: 18px; font-weight: 800; }
.pendientes b { display: block; font-size: 15px; font-weight: 650; }
.pendientes small { font-size: 13px; opacity: .9; }
.accesos { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 8px; }
.accesos a { display: flex; flex-direction: column; align-items: center; gap: 8px; font-size: 12.5px; font-weight: 570; color: var(--titulo); }
.accesos .ico { width: 62px; height: 62px; border-radius: 22px; display: grid; place-items: center; background: var(--blanco); color: var(--verde-osc); box-shadow: var(--sombra), 0 8px 20px -12px rgba(16, 40, 72, .3); transition: transform .15s; }
.accesos a:active .ico { transform: scale(.93); }
.dos { display: grid; grid-template-columns: repeat(auto-fit, minmax(140px, 1fr)); gap: 12px; }
.dato { display: flex; flex-direction: column; min-height: 136px; padding: 16px; border-radius: 24px; background: var(--blanco); color: var(--titulo) !important; box-shadow: var(--sombra), 0 10px 26px -18px rgba(16, 40, 72, .35); }
.dato > .fila-entre { font-size: 13px; font-weight: 600; color: var(--texto-2); margin-bottom: auto; }
.dato b { font-size: 34px; font-weight: 780; letter-spacing: -.035em; line-height: 1.05; margin-top: 12px; }
.dato b.txt { font-size: 19px; letter-spacing: -.015em; line-height: 1.2; }
.dato small { font-size: 12.5px; color: var(--texto-3); margin-top: 2px; }
.dato .vence { color: var(--ambar-texto); font-weight: 600; }
.verde { color: var(--verde-osc); }
.luz { width: 11px; height: 11px; border-radius: 50%; }
.luz.ok { background: var(--verde); box-shadow: 0 0 0 4px var(--verde-claro); }
.luz.warn { background: var(--naranja); box-shadow: 0 0 0 4px var(--naranja-claro); }
</style>
