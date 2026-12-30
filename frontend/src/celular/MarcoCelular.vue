<script setup lang="ts">
// Estructura de la versión para celular: Framework7 pone la página, el menú flotante y las hojas; las rutas y permisos son los mismos (vue-router).
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { f7App, f7Page, f7View } from 'framework7-vue'
import EncabezadoMovil from '@/layout/EncabezadoMovil.vue'
import MenuFlotante from './MenuFlotante.vue'
import HojaMenu from './HojaMenu.vue'
import Permisos from './Permisos.vue'
import { useSesion } from '@/stores/sesion'
import { usePreferencias } from '@/stores/preferencias'
import { oscuro } from '@/utils/tema'
import './celular.css'

const route = useRoute()
const s = useSesion()
const menu = ref(false)
const vuelta = ref(0)
/** Las pantallas de gestión no traen encabezado propio: se les pone uno. */
const encabezadoPropio = computed(() => !!route.meta.movil)
onMounted(() => { usePreferencias().cargar() })

function refrescar(listo: () => void) {
  vuelta.value++ // vuelve a montar la pantalla: cada una pide sus datos al abrir
  setTimeout(listo, 650)
}
</script>

<template>
  <f7App name="WOW! Time" theme="ios" :dark-mode="oscuro" :clicks="{ externalLinks: 'a' }">
    <f7View main :router="false">
      <f7Page ptr class="pagina-cel" @ptr:refresh="refrescar">
        <div :class="{ 'ptr-ignore': !route.meta.refresca }" class="lienzo">
          <EncabezadoMovil v-if="!encabezadoPropio" :titulo="(s.esGestion && s.sucursal?.nombre) || String(route.meta.titulo ?? '')" />
          <RouterView v-slot="{ Component }">
            <Transition name="pantalla">
              <div :key="`${route.path}#${vuelta}`" class="pantalla" :class="{ bordes: !encabezadoPropio }"><component :is="Component" /></div>
            </Transition>
          </RouterView>
        </div>
      </f7Page>
      <MenuFlotante :menu-abierto="menu" @menu="menu = true" />
    </f7View>
    <HojaMenu v-model="menu" />
    <Permisos />
  </f7App>
</template>

<style scoped>
.pagina-cel { background: var(--fondo); }
.pagina-cel :deep(> .page-content) { padding: 0; overscroll-behavior-y: contain; }
.lienzo { min-height: 100%; padding-bottom: calc(112px + env(safe-area-inset-bottom)); }
.pantalla.bordes { padding: 18px 16px 0; }
.pantalla-enter-active { transition: opacity .22s ease, transform .28s cubic-bezier(.2, .8, .2, 1); }
.pantalla-enter-from { opacity: 0; transform: translateY(10px); }
.pantalla-leave-active { display: none; }
@media (prefers-reduced-motion: reduce) { .pantalla-enter-active { transition: none; } }
@media (orientation: landscape) { .lienzo { padding-left: env(safe-area-inset-left); padding-right: env(safe-area-inset-right); } }
</style>
