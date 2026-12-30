<script setup lang="ts">
// Instalación, versión y actualización de la app en este equipo.
import { ref } from 'vue'
import Icono from '@/componentes/Icono.vue'
import { esIos } from '@/utils/dispositivo'
import { useUi } from '@/stores/ui'
import { actualizarAhora, buscando, buscarActualizacion, hayVersionNueva, VERSION } from '@/utils/actualizacion'
import { eventoInstalar, instalada, instalarApp } from '@/utils/instalar'
const ui = useUi()
const revisada = ref(false)
async function revisar() {
  await buscarActualizacion()
  setTimeout(() => { revisada.value = true }, 1500) // el navegador tarda un momento en comparar la versión
}
async function instalar() { if (await instalarApp()) ui.avisar('WOW! Time se instaló en tu equipo') }
</script>

<template>
  <div class="aplicacion">
    <div class="version">
      <div class="crecer"><b>Versión</b><small data-prueba="version">{{ VERSION }}</small></div>
      <button v-if="hayVersionNueva" class="btn btn-primario btn-ch" @click="actualizarAhora">Actualizar ahora</button>
      <button v-else class="btn btn-contorno btn-ch" :disabled="buscando" data-prueba="buscar-version" @click="revisar">{{ buscando ? 'Buscando…' : 'Buscar actualización' }}</button>
    </div>
    <p class="ayuda">{{ hayVersionNueva ? 'Hay una versión nueva lista.' : revisada ? 'Tienes la versión más reciente.' : 'La app se actualiza sola; no hace falta volver a instalarla.' }}</p>
    <p v-if="instalada" class="caja-ok"><Icono n="checkCirculo" :t="20" />WOW! Time ya está instalada en este equipo.</p>
    <template v-else-if="eventoInstalar">
      <p class="muted">Agrega WOW! Time a tu pantalla de inicio para registrar tu asistencia en un toque.</p>
      <button class="btn btn-primario btn-bloque" data-prueba="instalar" @click="instalar"><Icono n="instalar" :t="18" />Instalar WOW! Time</button>
    </template>
    <template v-else-if="esIos">
      <p class="muted">Para instalarla en iPhone o iPad, desde Safari:</p>
      <ol class="pasos">
        <li>Toca <b>Compartir</b> <Icono n="compartir" :t="16" /> en la barra del navegador.</li>
        <li>Elige <b>Agregar a inicio</b> y toca <b>Agregar</b>.</li>
        <li>Abre WOW! Time desde su ícono.</li>
      </ol>
    </template>
    <p v-else class="muted">Para instalarla, abre el menú de tu navegador y elige <b>Instalar aplicación</b> o <b>Agregar a la pantalla de inicio</b>.</p>
  </div>
</template>

<style scoped>
.aplicacion { display: flex; flex-direction: column; gap: 12px; }
.version { display: flex; align-items: center; gap: 12px; }
.version b { display: block; font-size: 15px; font-weight: 600; color: var(--titulo); }
.version small { color: var(--texto-3); font-size: 13px; }
.pasos { margin: 0; padding-left: 20px; display: flex; flex-direction: column; gap: 8px; color: var(--texto-2); }
.pasos .icono { vertical-align: -3px; }
</style>
