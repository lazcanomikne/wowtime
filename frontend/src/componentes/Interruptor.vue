<script setup lang="ts">
defineProps<{ modelValue: boolean; etiqueta: string; deshabilitado?: boolean }>()
defineEmits<{ 'update:modelValue': [v: boolean] }>()
</script>

<template>
  <button type="button" role="switch" class="interruptor" :class="{ si: modelValue }" :aria-checked="modelValue" :aria-label="etiqueta" :disabled="deshabilitado" @click="$emit('update:modelValue', !modelValue)"><span /></button>
</template>

<style scoped>
.interruptor { width: 52px; height: 32px; padding: 2px; border: 0; border-radius: 99px; background: var(--gris-300); flex-shrink: 0; transition: background .2s; }
.interruptor span { display: block; width: 28px; height: 28px; border-radius: 50%; background: #fff; box-shadow: 0 2px 6px rgba(0, 0, 0, .25); transition: transform .22s cubic-bezier(.3, 1.4, .6, 1); }
.interruptor.si { background: var(--verde); }
.interruptor.si span { transform: translateX(20px); }
.interruptor:disabled { opacity: .5; cursor: not-allowed; }
</style>
