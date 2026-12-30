<script setup lang="ts">
// Notificaciones push de este equipo y qué avisos se mandan.
import { computed, ref } from 'vue'
import Icono from '@/componentes/Icono.vue'
import Interruptor from '@/componentes/Interruptor.vue'
import { useSesion } from '@/stores/sesion'
import { useUi } from '@/stores/ui'
import { usePreferencias } from '@/stores/preferencias'
import { activarPush, desactivarPush, estadoPush, probarPush } from '@/utils/push'

const s = useSesion()
const ui = useUi()
const pref = usePreferencias()
const ocupado = ref(false)
const activo = computed(() => estadoPush.value === 'activo')
const puede = computed(() => estadoPush.value === 'activo' || estadoPush.value === 'inactivo')
const texto = computed(() => ({
  cargando: 'Revisando…',
  activo: 'Este equipo recibe avisos aunque la app esté cerrada.',
  inactivo: 'Actívalas para enterarte sin abrir la app.',
  bloqueado: 'El permiso está bloqueado. Actívalo en los ajustes del teléfono o del navegador, en Notificaciones, y vuelve a abrir la app.',
  instalar: 'En iPhone primero agrega WOW! Time a tu pantalla de inicio: toca Compartir y luego «Agregar a inicio». Ábrela desde ahí y actívalas.',
  'no-soportado': 'Este navegador no permite notificaciones push.',
  'sin-servidor': 'El servidor aún no tiene configuradas las notificaciones push.',
})[estadoPush.value])

async function hacer(fn: () => Promise<unknown>, ok?: string) {
  ocupado.value = true
  try { const r = await fn(); if (r !== false && ok) ui.avisar(ok) } catch (e) { ui.error(e) } finally { ocupado.value = false }
}
const cambiar = (v: boolean) => hacer(() => (v ? activarPush(s.me!.id) : desactivarPush()), v ? 'Notificaciones activadas en este equipo' : 'Notificaciones apagadas en este equipo')
</script>

<template>
  <div class="avisos-perfil">
    <div class="fila-aviso principal">
      <div class="crecer"><b>Notificaciones en este equipo</b><small>{{ texto }}</small></div>
      <Interruptor :model-value="activo" etiqueta="Notificaciones en este equipo" :deshabilitado="ocupado || !puede" data-prueba="push" @update:model-value="cambiar" />
    </div>
    <button v-if="activo" class="btn btn-verde-contorno btn-bloque" :disabled="ocupado" data-prueba="push-prueba" @click="hacer(probarPush, 'Prueba enviada: debe llegar en unos segundos')"><Icono n="campana" :t="18" />Enviar una prueba</button>
    <p class="subt">Qué quieres recibir</p>
    <div v-for="c in pref.categorias" :key="c.clave" class="fila-aviso">
      <div class="crecer"><b>{{ c.nombre }}</b><small>{{ c.descripcion }}</small></div>
      <Interruptor :model-value="!pref.silenciados.includes(c.clave)" :etiqueta="c.nombre" :data-prueba="`aviso-${c.clave}`" @update:model-value="v => hacer(() => pref.silenciar(c.clave, !v))" />
    </div>
    <p class="ayuda">Lo que apagues aquí sigue apareciendo en la campana, en todos tus equipos.</p>
  </div>
</template>

<style scoped>
.avisos-perfil { display: flex; flex-direction: column; gap: 14px; }
.fila-aviso { display: flex; align-items: center; gap: 14px; }
.fila-aviso b { display: block; font-size: 15px; font-weight: 600; color: var(--titulo); }
.fila-aviso small { display: block; font-size: 13px; color: var(--texto-3); line-height: 1.35; margin-top: 2px; }
.subt { font-size: 13px; font-weight: 650; color: var(--texto-3); margin-top: 6px; padding-top: 16px; border-top: 1px solid var(--gris-200); }
</style>
