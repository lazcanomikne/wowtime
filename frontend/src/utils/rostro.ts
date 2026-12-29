// Verificación facial en el teléfono con @vladmandic/human (MIT). Los modelos se sirven desde /modelos/human/
// (los copia scripts/modelos-rostro.mjs) y la librería se carga solo cuando se usa la cámara.
import type { Config, Human } from '@vladmandic/human'

/** Debe coincidir con ServicioRostro.Modelo del servidor. */
export const MODELO_ROSTRO = 'human-faceres-3.3.6'

/** Umbrales de la prueba de vida en el teléfono (el servidor decide la coincidencia). */
export const UMBRALES = {
  confianza: 0.6, // detección del rostro
  real: 0.5, // antispoof: foto o pantalla frente a la cámara
  vivo: 0.5, // liveness: rostro vivo
  tamano: 0.28, // ancho mínimo del rostro respecto al video
  parpadeoMin: 10, // ms
  parpadeoMax: 800, // ms
  tiempoMax: 40000 // ms antes de pedir que reintente
}

let instancia: Promise<Human> | null = null

export function cargarHuman(): Promise<Human> {
  instancia ??= (async () => {
    const { Human } = await import('@vladmandic/human')
    const config: Partial<Config> = {
      modelBasePath: '/modelos/human/',
      debug: false,
      cacheSensitivity: 0,
      filter: { enabled: true, equalization: true } as Config['filter'],
      face: {
        enabled: true,
        detector: { rotation: true, return: false, maxDetected: 2, minConfidence: 0.3 },
        mesh: { enabled: true },
        iris: { enabled: true },
        description: { enabled: true },
        emotion: { enabled: false },
        antispoof: { enabled: true },
        liveness: { enabled: true }
      } as Config['face'],
      body: { enabled: false } as Config['body'],
      hand: { enabled: false } as Config['hand'],
      object: { enabled: false } as Config['object'],
      segmentation: { enabled: false } as Config['segmentation'],
      gesture: { enabled: true }
    }
    const h = new Human(config)
    await h.load()
    await h.warmup()
    return h
  })().catch(e => { instancia = null; throw e })
  return instancia
}

/** Por qué no se puede usar la cámara en este navegador, o null si sí se puede. */
export function motivoSinCamara(): string | null {
  if (!window.isSecureContext) return 'La cámara solo funciona con conexión segura (https). Abre WOW! Time desde su dirección https.'
  if (!navigator.mediaDevices?.getUserMedia) return 'Este navegador no permite usar la cámara. Actualízalo o usa Chrome o Safari.'
  return null
}

/** Foto del cuadro actual del video, sin espejo, reducida a 640 px de ancho, en JPEG. */
export function fotoDeVideo(video: HTMLVideoElement): Promise<Blob> {
  const escala = Math.min(1, 640 / video.videoWidth)
  const c = document.createElement('canvas')
  c.width = Math.round(video.videoWidth * escala)
  c.height = Math.round(video.videoHeight * escala)
  c.getContext('2d')!.drawImage(video, 0, 0, c.width, c.height)
  return new Promise((ok, mal) => c.toBlob(b => (b ? ok(b) : mal(new Error('No se pudo tomar la foto.'))), 'image/jpeg', 0.85))
}
