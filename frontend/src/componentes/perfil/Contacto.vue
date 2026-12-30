<script setup lang="ts">
// Teléfono y contacto de emergencia.
import { computed, onMounted, reactive, ref } from 'vue'
import { api } from '@/api'
import Icono from '@/componentes/Icono.vue'
import { useSesion } from '@/stores/sesion'
import { useUi } from '@/stores/ui'

const s = useSesion()
const ui = useUi()
const col = computed(() => s.me?.colaborador ?? null)
const contacto = reactive({ telefono: '', contactoEmergenciaNombre: '', contactoEmergenciaTelefono: '' })
const original = ref('')
const cargado = ref(false) // sin los datos guardados no se deja guardar: se borraría el contacto de emergencia
const guardandoContacto = ref(false)
const intentoContacto = ref(false)
const telValido = (t: string) => !t.trim() || /^[\d\s()+-]{7,20}$/.test(t.trim())
const erroresContacto = computed(() => {
  const e: Record<string, string> = {}
  if (!telValido(contacto.telefono)) e.telefono = 'Escribe un teléfono válido (solo números, de 7 a 20 dígitos).'
  if (!telValido(contacto.contactoEmergenciaTelefono)) e.emergenciaTel = 'Escribe un teléfono válido.'
  if (contacto.contactoEmergenciaTelefono.trim() && !contacto.contactoEmergenciaNombre.trim()) e.emergenciaNombre = 'Escribe el nombre de tu contacto.'
  return e
})
const contactoCambiado = computed(() => JSON.stringify(contacto) !== original.value)
async function cargarContacto() {
  if (!col.value) return
  contacto.telefono = col.value.telefono ?? ''
  try {
    const c = await api.get(`/colaboradores/${col.value.id}`)
    contacto.telefono = c.personales?.telefono ?? contacto.telefono
    contacto.contactoEmergenciaNombre = c.personales?.contactoEmergenciaNombre ?? ''
    contacto.contactoEmergenciaTelefono = c.personales?.contactoEmergenciaTelefono ?? ''
    cargado.value = true
  } catch (e) { ui.error(e) }
  original.value = JSON.stringify(contacto)
}
async function guardarContacto() {
  intentoContacto.value = true
  if (Object.keys(erroresContacto.value).length) return
  guardandoContacto.value = true
  try {
    await api.put('/me', {
      telefono: contacto.telefono.trim() || null, email: col.value?.email ?? null,
      contactoEmergenciaNombre: contacto.contactoEmergenciaNombre.trim() || null, contactoEmergenciaTelefono: contacto.contactoEmergenciaTelefono.trim() || null,
    })
    original.value = JSON.stringify(contacto)
    intentoContacto.value = false
    ui.avisar('Datos de contacto guardados')
    s.cargar()
  } catch (e) { ui.error(e) } finally { guardandoContacto.value = false }
}
onMounted(cargarContacto)
</script>

<template>
  <form class="columna" novalidate @submit.prevent="guardarContacto">
    <div class="campo">
      <label for="pf-tel">Teléfono</label>
      <div class="con-icono"><Icono n="telefono" :t="18" /><input id="pf-tel" v-model="contacto.telefono" type="tel" inputmode="tel" autocomplete="tel" class="entrada" :class="{ error: intentoContacto && erroresContacto.telefono }" placeholder="81 1234 5678" /></div>
      <span v-if="intentoContacto && erroresContacto.telefono" class="error-campo">{{ erroresContacto.telefono }}</span>
    </div>
    <div class="campo">
      <label for="pf-en">Contacto de emergencia</label>
      <div class="con-icono"><Icono n="persona" :t="18" /><input id="pf-en" v-model="contacto.contactoEmergenciaNombre" class="entrada" :class="{ error: intentoContacto && erroresContacto.emergenciaNombre }" placeholder="Nombre completo" /></div>
      <span v-if="intentoContacto && erroresContacto.emergenciaNombre" class="error-campo">{{ erroresContacto.emergenciaNombre }}</span>
    </div>
    <div class="campo">
      <label for="pf-et">Teléfono de emergencia</label>
      <div class="con-icono"><Icono n="telefono" :t="18" /><input id="pf-et" v-model="contacto.contactoEmergenciaTelefono" type="tel" inputmode="tel" class="entrada" :class="{ error: intentoContacto && erroresContacto.emergenciaTel }" placeholder="81 1234 5678" /></div>
      <span v-if="intentoContacto && erroresContacto.emergenciaTel" class="error-campo">{{ erroresContacto.emergenciaTel }}</span>
    </div>
    <div><button class="btn btn-primario" :disabled="!cargado || guardandoContacto || !contactoCambiado" data-prueba="guardar-contacto">Guardar cambios</button></div>
  </form>
</template>
