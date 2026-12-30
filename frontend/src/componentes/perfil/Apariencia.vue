<script setup lang="ts">
// Apariencia: automática (la del equipo), clara u oscura.
import Icono from '@/componentes/Icono.vue'
import { useUi } from '@/stores/ui'
import { elegirTema, tema, type Tema } from '@/utils/tema'
const ui = useUi()
const OPCIONES: { v: Tema; t: string; i: string }[] = [{ v: 'auto', t: 'Automático', i: 'celular' }, { v: 'claro', t: 'Claro', i: 'sol' }, { v: 'oscuro', t: 'Oscuro', i: 'luna' }]
const elegir = (t: Tema) => elegirTema(t).catch(() => ui.avisar('Se cambió en este equipo; se guardará en tu cuenta cuando haya conexión.', 'info'))
</script>

<template>
  <div class="apariencia" role="radiogroup" aria-label="Apariencia">
    <button v-for="o in OPCIONES" :key="o.v" type="button" role="radio" :aria-checked="tema === o.v" class="opcion" :class="{ sel: tema === o.v }" :data-prueba="`tema-${o.v}`" @click="elegir(o.v)">
      <span class="muestra" :class="o.v"><i /><i /><i /></span>
      <span class="nombre"><Icono :n="o.i" :t="16" />{{ o.t }}</span>
    </button>
  </div>
</template>

<style scoped>
.apariencia { display: grid; grid-template-columns: repeat(3, 1fr); gap: 10px; }
.opcion { padding: 8px 8px 10px; border: 2px solid var(--gris-200); border-radius: 16px; background: var(--blanco); color: var(--texto-2); font-size: 13px; font-weight: 600; transition: border-color .15s; }
.opcion.sel { border-color: var(--verde); color: var(--verde-texto); }
.muestra { display: flex; flex-direction: column; justify-content: flex-end; gap: 5px; height: 62px; padding: 9px; border-radius: 10px; margin-bottom: 9px; }
.muestra i { display: block; height: 7px; border-radius: 4px; background: currentColor; }
.muestra i:nth-child(1) { width: 46%; background: #0aaa4a; margin-bottom: auto; }
.muestra i:nth-child(2) { width: 90%; opacity: .5; }
.muestra i:nth-child(3) { width: 64%; opacity: .3; }
.muestra.claro { background: #eef2f8; color: #102848; }
.muestra.oscuro { background: #0a101c; color: #dde4f0; }
.muestra.auto { background: linear-gradient(115deg, #eef2f8 50%, #0a101c 50.5%); color: #7f8da6; }
.nombre { display: flex; align-items: center; justify-content: center; gap: 5px; white-space: nowrap; }
@media (max-width: 380px) { .nombre { font-size: 12px; } .nombre .icono { display: none; } }
</style>
