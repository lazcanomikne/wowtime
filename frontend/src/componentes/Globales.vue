<script setup lang="ts">
// Avisos flotantes y diálogo de confirmación (con texto opcional, p. ej. motivo de rechazo).
import { ref, watch } from 'vue'
import { useUi } from '@/stores/ui'
import Modal from './Modal.vue'
import Icono from './Icono.vue'
import { actualizarAhora, hayVersionNueva } from '@/utils/actualizacion'
const ui = useUi()
const texto = ref('')
const intento = ref(false)
watch(() => ui.confirmacion, () => { texto.value = ''; intento.value = false })
function aceptar() {
  const c = ui.confirmacion!
  if (c.pedirTexto?.obligatorio && !texto.value.trim()) { intento.value = true; return }
  ui.cerrarConfirmacion({ ok: true, texto: texto.value.trim() })
}
</script>

<template>
  <div class="avisos" aria-live="polite">
    <TransitionGroup name="aviso">
      <div v-for="a in ui.avisos" :key="a.id" class="aviso" :class="a.tipo">
        <Icono :n="a.tipo === 'ok' ? 'checkCirculo' : a.tipo === 'error' ? 'alertaCirculo' : 'info'" :t="20" />
        <span>{{ a.texto }}</span>
      </div>
    </TransitionGroup>
  </div>
  <div v-if="hayVersionNueva" class="version-nueva" role="status" data-prueba="version-nueva">
    <Icono n="destellos" :t="20" /><span>Hay una versión nueva</span><button @click="actualizarAhora">Actualizar</button>
  </div>
  <Modal v-if="ui.confirmacion" :titulo="ui.confirmacion.titulo" :ancho="460" @cerrar="ui.cerrarConfirmacion({ ok: false })">
    <p v-if="ui.confirmacion.mensaje" class="msg">{{ ui.confirmacion.mensaje }}</p>
    <div v-if="ui.confirmacion.pedirTexto" class="campo" style="margin-top: 14px">
      <label for="conf-texto">{{ ui.confirmacion.pedirTexto.etiqueta }}</label>
      <textarea id="conf-texto" v-model="texto" class="entrada" :class="{ error: intento && !texto.trim() }" :placeholder="ui.confirmacion.pedirTexto.placeholder" rows="3" />
      <span v-if="intento && !texto.trim()" class="error-campo">Este dato es obligatorio.</span>
    </div>
    <template #pie>
      <button class="btn btn-contorno" @click="ui.cerrarConfirmacion({ ok: false })">{{ ui.confirmacion.cancelar ?? 'Cancelar' }}</button>
      <button class="btn" :class="ui.confirmacion.peligro ? 'btn-peligro' : 'btn-primario'" data-prueba="confirmar" @click="aceptar">{{ ui.confirmacion.aceptar ?? 'Aceptar' }}</button>
    </template>
  </Modal>
</template>

<style scoped>
.avisos { position: fixed; right: 18px; bottom: 18px; z-index: 15000; display: flex; flex-direction: column; gap: 10px; max-width: min(420px, calc(100vw - 36px)); }
.aviso { display: flex; gap: 10px; align-items: flex-start; padding: 13px 16px; border-radius: 10px; background: var(--blanco); box-shadow: var(--sombra-m); border-left: 4px solid var(--verde); font-size: 14.5px; color: var(--titulo); }
.aviso.ok { color: var(--verde-texto); }
.aviso.ok span { color: var(--titulo); }
.aviso.error { border-left-color: var(--rojo); color: var(--rojo-texto); }
.aviso.error span { color: var(--titulo); }
.aviso.info { border-left-color: var(--azul); color: var(--azul); }
.aviso.info span { color: var(--titulo); }
.aviso-enter-from, .aviso-leave-to { opacity: 0; transform: translateY(10px); }
.aviso-enter-active, .aviso-leave-active { transition: all .2s; }
.version-nueva { position: fixed; left: 50%; bottom: calc(18px + env(safe-area-inset-bottom)); transform: translateX(-50%); z-index: 13900; display: flex; align-items: center; gap: 10px; padding: 8px 8px 8px 16px; border-radius: 99px; background: var(--navy); color: #fff; font-size: 14px; font-weight: 550; white-space: nowrap; box-shadow: var(--sombra-m); border: 1px solid rgba(255,255,255,.14); }
.version-nueva button { height: 34px; padding: 0 16px; border: 0; border-radius: 99px; background: var(--verde); color: #fff; font-weight: 650; }
.msg { color: var(--texto-2); font-size: 15px; }
@media (max-width: 767px) { .version-nueva { bottom: calc(100px + env(safe-area-inset-bottom)); } .avisos { bottom: calc(104px + env(safe-area-inset-bottom)); right: 12px; left: 12px; max-width: none; } }
</style>
