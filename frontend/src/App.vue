<script setup lang="ts">
import { onMounted } from 'vue'
import { useRouter } from 'vue-router'
import Globales from '@/componentes/Globales.vue'
import { useSesion } from '@/stores/sesion'
import { iniciarActualizaciones } from '@/utils/actualizacion'
import '@/utils/tema'
import '@/utils/instalar'

const s = useSesion()
const router = useRouter()
onMounted(() => s.cargarMarca())
iniciarActualizaciones(router)
// Al tocar una notificación con la app abierta, el service worker pide abrir la pantalla correspondiente
navigator.serviceWorker?.addEventListener('message', e => { if (e.data?.tipo === 'abrir' && typeof e.data.ruta === 'string' && e.data.ruta.startsWith('/')) router.push(e.data.ruta) })
</script>

<template>
  <RouterView />
  <Globales />
</template>
