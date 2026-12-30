<script setup lang="ts">
// Perfil en computadora: foto, datos, contacto, apariencia, notificaciones, equipos, contraseña y app. En celular se usa movil/PerfilMovil.
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import Icono from '@/componentes/Icono.vue'
import Avatar from '@/componentes/Avatar.vue'
import Apariencia from '@/componentes/perfil/Apariencia.vue'
import Aplicacion from '@/componentes/perfil/Aplicacion.vue'
import Avisos from '@/componentes/perfil/Avisos.vue'
import Contacto from '@/componentes/perfil/Contacto.vue'
import Contrasena from '@/componentes/perfil/Contrasena.vue'
import Sesiones from '@/componentes/perfil/Sesiones.vue'
import RegistroFacial from '@/componentes/RegistroFacial.vue'
import { useSesion } from '@/stores/sesion'
import { useFotoPerfil } from '@/utils/foto'
import { fechaMedia } from '@/utils/formato'

const s = useSesion()
const route = useRoute()
const router = useRouter()
const me = computed(() => s.me)
const col = computed(() => s.me?.colaborador ?? null)

// ───── Foto ─────
const archivo = ref<HTMLInputElement>()
const { subiendo, cambiarFoto } = useFotoPerfil()

// ───── Sesión ─────
async function salir() { await s.salir(); router.push('/login') }

function irAContrasena() {
  const id = route.hash.slice(1)
  if (id !== 'contrasena' && id !== 'rostro') return
  nextTick(() => setTimeout(() => document.getElementById(id)?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 300))
}
onMounted(irAContrasena)
watch(() => route.hash, irAContrasena)
</script>

<template>
  <div class="perfil">
    <div class="contenido">
      <div class="encabezado">
        <div>
          <h1 class="titulo-pagina">Mi perfil</h1>
          <p class="subtitulo-pagina">Tus datos, contraseña, apariencia y notificaciones.</p>
        </div>
      </div>

      <p v-if="me?.debeCambiarPassword" class="caja-aviso" role="alert" data-prueba="aviso-temporal">
        <Icono n="alerta" :t="20" /><span><b>Debes cambiar tu contraseña temporal</b> antes de continuar usando WOW! Time.</span>
      </p>

      <div class="rejilla">
        <!-- Datos -->
        <section class="tarjeta ficha">
          <div class="foto">
            <Avatar :nombre="me?.nombre" :iniciales="col?.iniciales" :foto="col?.fotoUrl" :t="112" />
            <template v-if="col">
              <button class="btn btn-contorno btn-ch" :disabled="subiendo" data-prueba="cambiar-foto" @click="archivo?.click()">
                <span v-if="subiendo" class="spinner" style="width: 14px; height: 14px" /><Icono v-else n="camara" :t="16" />Cambiar foto
              </button>
              <input ref="archivo" type="file" accept="image/*" class="oculto" @change="cambiarFoto" />
            </template>
          </div>
          <div class="datos">
            <h2 class="nombre">{{ me?.nombre }}</h2>
            <p class="puesto">{{ col?.puesto ?? s.rolTexto }}</p>
            <dl>
              <template v-if="col">
                <div><dt>Número</dt><dd>{{ col.numero }}</dd></div>
                <div><dt>Sucursal</dt><dd>{{ col.sucursal ?? '—' }}</dd></div>
                <div><dt>Área</dt><dd>{{ col.area ?? '—' }}</dd></div>
                <div><dt>Supervisor</dt><dd>{{ col.supervisor?.nombre ?? 'Sin supervisor asignado' }}</dd></div>
                <div v-if="col.fechaIngreso"><dt>Ingreso</dt><dd>{{ fechaMedia(col.fechaIngreso, true) }}</dd></div>
              </template>
              <div><dt>Correo</dt><dd>{{ me?.email }}</dd></div>
              <div><dt>Roles</dt><dd>{{ me?.rolesTexto.join(', ') }}</dd></div>
            </dl>
          </div>
        </section>

        <!-- Contacto -->
        <section v-if="col" class="tarjeta">
          <div class="tarjeta-cabecera"><h2 class="titulo-tarjeta">Datos de contacto</h2></div>
          <Contacto />
        </section>

        <!-- Verificación facial -->
        <RegistroFacial v-if="col && s.tiene('asistencia.registrar')" />

        <!-- Contraseña -->
        <section id="contrasena" class="tarjeta" :class="{ resaltada: me?.debeCambiarPassword }">
          <div class="tarjeta-cabecera">
            <div class="izq"><span class="ico"><Icono n="candado" :t="20" /></span><h2 class="titulo-tarjeta">Cambiar contraseña</h2></div>
          </div>
          <Contrasena />
        </section>

        <!-- Preferencias, equipos y app -->
        <section class="tarjeta">
          <div class="tarjeta-cabecera"><div class="izq"><span class="ico"><Icono n="sol" :t="20" /></span><h2 class="titulo-tarjeta">Apariencia</h2></div></div>
          <Apariencia />
        </section>
        <section class="tarjeta">
          <div class="tarjeta-cabecera"><div class="izq"><span class="ico"><Icono n="campana" :t="20" /></span><h2 class="titulo-tarjeta">Notificaciones</h2></div></div>
          <Avisos />
        </section>
        <section class="tarjeta">
          <div class="tarjeta-cabecera"><div class="izq"><span class="ico"><Icono n="monitor" :t="20" /></span><h2 class="titulo-tarjeta">Equipos con tu sesión</h2></div></div>
          <Sesiones />
        </section>
        <section class="tarjeta">
          <div class="tarjeta-cabecera"><div class="izq"><span class="ico"><Icono n="instalar" :t="20" /></span><h2 class="titulo-tarjeta">Aplicación</h2></div></div>
          <Aplicacion />
        </section>
      </div>

      <button class="btn btn-rechazar salir" data-prueba="cerrar-sesion" @click="salir"><Icono n="salir" :t="18" />Cerrar sesión</button>
    </div>
  </div>
</template>

<style scoped>
.perfil .contenido { display: flex; flex-direction: column; gap: 20px; }
.encabezado { display: flex; justify-content: space-between; align-items: flex-start; gap: 20px; }
.rejilla { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 20px; align-items: start; }
.ficha { display: flex; gap: 24px; align-items: flex-start; grid-column: 1 / -1; }
.foto { display: flex; flex-direction: column; align-items: center; gap: 12px; flex-shrink: 0; }
.datos { flex: 1; min-width: 0; }
.nombre { font-size: 26px; font-weight: 800; letter-spacing: -.02em; }
.puesto { color: var(--texto-2); font-size: 16px; margin-top: 2px; }
dl { display: grid; grid-template-columns: repeat(auto-fill, minmax(200px, 1fr)); gap: 12px 20px; margin: 18px 0 0; }
dl div { min-width: 0; }
dt { font-size: 13px; color: var(--texto-3); }
dd { margin: 2px 0 0; font-weight: 600; color: var(--titulo); overflow-wrap: anywhere; }
.ico { width: 40px; height: 40px; border-radius: 50%; display: grid; place-items: center; background: var(--verde-claro); color: var(--verde-texto); }
.resaltada { border-color: var(--ambar-borde); box-shadow: 0 0 0 3px var(--ambar-claro); }
#contrasena { scroll-margin-top: calc(var(--barra-alto) + 16px); }
.salir { align-self: flex-start; }
@media (max-width: 900px) { .rejilla { grid-template-columns: 1fr; } }
@media (max-width: 600px) {
  .ficha { flex-direction: column; align-items: center; text-align: center; }
  dl { grid-template-columns: 1fr 1fr; text-align: left; }
  .salir { align-self: stretch; }
  #contrasena { scroll-margin-top: 80px; }
}
</style>
