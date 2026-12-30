<script setup lang="ts">
// Permiso de ubicación del equipo para validar la checada.
import { computed } from 'vue'
import Icono from '@/componentes/Icono.vue'
import { esIos } from '@/utils/dispositivo'
import { useUi } from '@/stores/ui'
import { useUbicacion } from '@/utils/ubicacion'
const ui = useUi()
const { estado, pidiendo, pedir } = useUbicacion()
const ayuda = computed(() => (esIos
  ? 'Abre Ajustes › Privacidad y seguridad › Localización, busca la app o Safari y elige «Al usar la app».'
  : 'Mantén presionado el ícono de la app › Información › Permisos › Ubicación, y elige «Permitir solo con la app en uso».'))
async function compartir() { if (await pedir()) ui.avisar('Ubicación compartida con WOW! Time') }
</script>

<template>
  <div class="ubicacion">
    <p v-if="estado === 'permitida'" class="caja-ok"><Icono n="checkCirculo" :t="20" />Este equipo comparte su ubicación.</p>
    <p v-else-if="estado === 'bloqueada'" class="caja-aviso"><Icono n="candado" :t="20" /><span><b>El permiso está bloqueado.</b> {{ ayuda }}</span></p>
    <p v-else-if="estado === 'no-soportada'" class="caja-aviso"><Icono n="alerta" :t="20" />Este equipo no puede dar su ubicación.</p>
    <p class="muted">Se usa solo al registrar tu entrada o tu salida, para validar que estás en el lugar autorizado. WOW! Time no te sigue durante el día.</p>
    <button v-if="estado === 'por-pedir'" class="btn btn-primario btn-bloque" :disabled="pidiendo" data-prueba="compartir-ubicacion" @click="compartir"><span v-if="pidiendo" class="spinner" style="width: 16px; height: 16px; border-top-color: #fff" /><Icono v-else n="ubicacion" :t="18" />Compartir mi ubicación</button>
  </div>
</template>

<style scoped>
.ubicacion { display: flex; flex-direction: column; gap: 14px; }
.muted { font-size: 14px; }
</style>
