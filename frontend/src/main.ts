import { createApp } from 'vue'
import { createPinia } from 'pinia'
import App from './App.vue'
import router from './router'
import { configurarExpiracion } from './api'
import './estilos/base.css'
import { esTelefono } from './utils/dispositivo'

const app = createApp(App)
app.use(createPinia())
app.use(router)
configurarExpiracion(() => {
  if (!router.currentRoute.value.meta.publica) router.push({ path: '/login', query: { expirada: '1' } })
})
// La versión para celular carga Framework7 antes de dibujar; en computadora no se descarga
if (esTelefono) await (await import('./celular/arranque')).prepararCelular()
app.mount('#app')
