<script setup lang="ts">
// Cambio de contraseña. Al cambiarla se cierran las sesiones de los demás equipos.
import { computed, reactive, ref } from 'vue'
import { api } from '@/api'
import Icono from '@/componentes/Icono.vue'
import { useSesion } from '@/stores/sesion'
import { usePreferencias } from '@/stores/preferencias'
import { useUi } from '@/stores/ui'

const s = useSesion()
const ui = useUi()
const me = computed(() => s.me)
const pwd = reactive({ actual: '', nueva: '', confirmar: '' })
const verPwd = ref(false)
const intentoPwd = ref(false)
const guardandoPwd = ref(false)
const errorPwd = ref<string | null>(null)
const okPwd = ref(false)
const erroresPwd = computed(() => {
  const e: Record<string, string> = {}
  if (!pwd.actual) e.actual = 'Escribe tu contraseña actual.'
  if (pwd.nueva.length < 8 || !/\d/.test(pwd.nueva) || !/[a-zA-ZáéíóúñÁÉÍÓÚÑ]/.test(pwd.nueva)) e.nueva = 'Al menos 8 caracteres, con letras y números.'
  else if (pwd.nueva === pwd.actual) e.nueva = 'La nueva contraseña debe ser distinta de la actual.'
  if (pwd.confirmar !== pwd.nueva) e.confirmar = 'Las contraseñas no coinciden.'
  return e
})
async function cambiarPassword() {
  intentoPwd.value = true; errorPwd.value = null; okPwd.value = false
  if (Object.keys(erroresPwd.value).length) return
  guardandoPwd.value = true
  try {
    await api.post('/auth/cambiar-password', { passwordActual: pwd.actual, passwordNueva: pwd.nueva })
    // El servidor cierra las demás sesiones; se vuelve a entrar con la contraseña nueva para conservar esta.
    try { await s.entrar(me.value!.email, pwd.nueva); await usePreferencias().cargar() } catch { /* si falla, la siguiente petición pedirá iniciar sesión */ }
    Object.assign(pwd, { actual: '', nueva: '', confirmar: '' })
    intentoPwd.value = false
    okPwd.value = true
    ui.avisar('Contraseña actualizada')
  } catch (e) {
    errorPwd.value = e instanceof Error ? e.message : 'No se pudo cambiar la contraseña.'
  } finally { guardandoPwd.value = false }
}
</script>

<template>
  <form class="columna" novalidate @submit.prevent="cambiarPassword">
    <div class="campo">
      <label for="pw-actual">Contraseña actual</label>
      <input id="pw-actual" v-model="pwd.actual" :type="verPwd ? 'text' : 'password'" autocomplete="current-password" class="entrada" :class="{ error: intentoPwd && erroresPwd.actual }" />
      <span v-if="intentoPwd && erroresPwd.actual" class="error-campo">{{ erroresPwd.actual }}</span>
    </div>
    <div class="campo">
      <label for="pw-nueva">Nueva contraseña</label>
      <input id="pw-nueva" v-model="pwd.nueva" :type="verPwd ? 'text' : 'password'" autocomplete="new-password" class="entrada" :class="{ error: intentoPwd && erroresPwd.nueva }" />
      <span v-if="intentoPwd && erroresPwd.nueva" class="error-campo">{{ erroresPwd.nueva }}</span>
      <span v-else class="ayuda">Al menos 8 caracteres, con letras y números.</span>
    </div>
    <div class="campo">
      <label for="pw-conf">Confirmar nueva contraseña</label>
      <input id="pw-conf" v-model="pwd.confirmar" :type="verPwd ? 'text' : 'password'" autocomplete="new-password" class="entrada" :class="{ error: intentoPwd && erroresPwd.confirmar }" />
      <span v-if="intentoPwd && erroresPwd.confirmar" class="error-campo">{{ erroresPwd.confirmar }}</span>
    </div>
    <label class="casilla"><input v-model="verPwd" type="checkbox" />Mostrar contraseñas</label>
    <p v-if="errorPwd" class="caja-alerta err" role="alert"><Icono n="alertaCirculo" :t="20" />{{ errorPwd }}</p>
    <p v-if="okPwd" class="caja-ok"><Icono n="checkCirculo" :t="20" />Tu contraseña se cambió. Se cerraron tus otras sesiones.</p>
    <div><button class="btn btn-primario" :disabled="guardandoPwd" data-prueba="cambiar-password">Cambiar contraseña</button></div>
  </form>
</template>

<style scoped>
.err { font-size: 14px; color: var(--rojo-texto); padding: 10px 14px; }
</style>
