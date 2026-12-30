// Prepara Framework7 (solo en teléfonos) antes de dibujar la app.
import Framework7 from 'framework7/lite'
import Framework7Vue from 'framework7-vue'
import Popup from 'framework7/components/popup'
import Sheet from 'framework7/components/sheet'
import Preloader from 'framework7/components/preloader'
import PullToRefresh from 'framework7/components/pull-to-refresh'
import estilos from './celular-framework7.css?url'

export async function prepararCelular() {
  Framework7.use([Popup, Sheet, Preloader, PullToRefresh, Framework7Vue])
  document.documentElement.classList.add('celular')
  // Va primero en el documento: así las reglas propias (base.css) mandan sobre las generales de Framework7
  await new Promise<void>(listo => {
    const l = document.createElement('link')
    l.rel = 'stylesheet'; l.href = estilos
    l.onload = l.onerror = () => listo()
    document.head.prepend(l)
  })
}
