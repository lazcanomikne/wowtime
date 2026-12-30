<script setup lang="ts">
// Resultado del reconocimiento facial de una checada. No muestra nada si la checada no lo usó (terminal, RH, persona exceptuada).
import { computed } from 'vue'
import Icono from '@/componentes/Icono.vue'
const props = defineProps<{ similitud?: number | null; verificado?: boolean | null }>()
const e = computed(() => {
  const p = `${Math.round((props.similitud ?? 0) * 100)} % de coincidencia`
  return props.verificado ? { c: 'ok', t: `Rostro verificado: ${p}` } : props.verificado === false ? { c: 'no', t: 'Rostro no verificado: RH rechazó el registro facial' } : { c: 'espera', t: `Rostro por confirmar: ${p}; falta que RH apruebe el registro facial` }
})
</script>

<template>
  <span v-if="similitud != null" class="sello-rostro" :class="e.c" role="img" :aria-label="e.t" :title="e.t"><Icono n="rostro" :t="17" /></span>
</template>

<style scoped>
.sello-rostro { width: 30px; height: 30px; border-radius: 9px; display: grid; place-items: center; flex-shrink: 0; }
.ok { background: var(--verde-claro); color: var(--verde-texto); }
.espera { background: var(--naranja-claro); color: var(--naranja-texto); }
.no { background: var(--rojo-claro); color: var(--rojo-texto); }
</style>
