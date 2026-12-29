// Copia los modelos de verificación facial de @vladmandic/human a public/modelos/human/ (se ejecuta antes de dev y build).
// No se versionan: vienen del paquete instalado con npm, en la versión exacta de package.json.
import { copyFileSync, existsSync, mkdirSync, statSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'

const raiz = join(dirname(fileURLToPath(import.meta.url)), '..')
const origen = join(raiz, 'node_modules', '@vladmandic', 'human', 'models')
const destino = join(raiz, 'public', 'modelos', 'human')
const modelos = ['blazeface', 'facemesh', 'iris', 'faceres', 'antispoof', 'liveness']

mkdirSync(destino, { recursive: true })
let copiados = 0
for (const m of modelos) {
  for (const ext of ['json', 'bin']) {
    const a = join(origen, `${m}.${ext}`), b = join(destino, `${m}.${ext}`)
    if (!existsSync(a)) throw new Error(`Falta el modelo ${m}.${ext}. Ejecuta npm install.`)
    if (existsSync(b) && statSync(b).size === statSync(a).size) continue
    copyFileSync(a, b); copiados++
  }
}
console.log(`Modelos de verificación facial listos en public/modelos/human (${copiados} copiados).`)
