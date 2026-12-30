<script setup lang="ts">
// Inicio en computadora según rol: resumen de la sucursal (RH) o inicio del colaborador. En celular se usa movil/InicioMovil.
import { defineAsyncComponent } from 'vue'
import { useSesion } from '@/stores/sesion'
const s = useSesion()
const Dashboard = defineAsyncComponent(() => import('./rh/Dashboard.vue'))
const InicioColaborador = defineAsyncComponent(() => import('./autoservicio/InicioColaborador.vue'))
</script>

<template>
  <Dashboard v-if="s.esGestion" />
  <InicioColaborador v-else />
</template>
