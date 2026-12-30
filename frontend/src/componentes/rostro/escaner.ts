// Dibujo del escaneo facial. Todo sale de la malla real que calcula la librería en el equipo (468 puntos con profundidad):
// la nube de puntos es esa malla, densificada dentro de sus propios triángulos, y el color indica qué tan cerca está cada punto.
// La profundidad la estima el modelo a partir de la cámara; no se usa un sensor LiDAR (la web no tiene acceso a él).

export type Punto3 = [number, number, number]
type Trazo = CanvasRenderingContext2D

const PUNTOS = 468
const TONOS = 24
const NUBE = 3200 // puntos intermedios, repartidos según el área de cada triángulo
const VUELTA = 1500 // ms que tarda el haz en recorrer el rostro
const movimiento = matchMedia('(prefers-reduced-motion: reduce)')

/** Rampa por profundidad: cerca blanco-menta, luego verde, cian y azul violeta al fondo. */
const RAMPA = (() => {
  const c = [[236, 255, 246], [74, 247, 170], [20, 214, 190], [32, 156, 255], [96, 84, 232]]
  return Array.from({ length: TONOS }, (_, i) => {
    const t = (i / (TONOS - 1)) * (c.length - 1)
    const a = Math.min(Math.floor(t), c.length - 2)
    return `rgb(${c[a].map((v, k) => Math.round(v + (c[a + 1][k] - v) * (t - a))).join(',')})`
  })
})()

/** Azar fijo, para que la nube no parpadee. */
function azar(s: number) { return () => { s = (s * 16807) % 2147483647; return s / 2147483647 } }

export class Escaner {
  private aristas: [number, number][] = []
  private muestras: { a: number; b: number; c: number; u: number; v: number; w: number }[] = []
  private meta: Float32Array | null = null
  private act: Float32Array | null = null
  private visible = 0
  private barrido = 0
  private previo = 0
  /** Parte del rostro que ya recorrió el haz (0 a 1). */
  revelado = 0

  constructor(triangulos: number[], plano: [number, number][]) {
    const area = (a: number, b: number, c: number) => Math.abs((plano[b][0] - plano[a][0]) * (plano[c][1] - plano[a][1]) - (plano[c][0] - plano[a][0]) * (plano[b][1] - plano[a][1]))
    let total = 0, resto = 0
    for (let i = 0; i < triangulos.length; i += 3) total += area(triangulos[i], triangulos[i + 1], triangulos[i + 2])
    const vistas = new Set<number>()
    const r = azar(7)
    for (let i = 0; i < triangulos.length; i += 3) {
      const t = [triangulos[i], triangulos[i + 1], triangulos[i + 2]]
      for (let k = 0; k < 3; k++) {
        const a = Math.min(t[k], t[(k + 1) % 3]), b = Math.max(t[k], t[(k + 1) % 3])
        if (!vistas.has(a * 1000 + b)) { vistas.add(a * 1000 + b); this.aristas.push([a, b]) }
      }
      resto += (area(t[0], t[1], t[2]) / total) * NUBE
      for (; resto >= 1; resto--) {
        let u = r(), v = r()
        if (u + v > 1) { u = 1 - u; v = 1 - v }
        this.muestras.push({ a: t[0] * 3, b: t[1] * 3, c: t[2] * 3, u, v, w: 1 - u - v })
      }
    }
  }

  get puntos() { return Math.round(PUNTOS * this.revelado) }

  /** Nueva malla de la librería (coordenadas 0 a 1 del video; z negativa hacia la cámara), o null si no hay rostro. */
  actualizar(malla: Punto3[] | null, proporcion: number) {
    if (!malla || malla.length < PUNTOS) { this.meta = null; return }
    const m = new Float32Array(PUNTOS * 3)
    let zMin = Infinity, zMax = -Infinity
    for (let i = 0; i < PUNTOS; i++) { const z = malla[i][2] ?? 0; if (z < zMin) zMin = z; if (z > zMax) zMax = z }
    const rango = zMax - zMin || 1
    for (let i = 0; i < PUNTOS; i++) {
      m[i * 3] = malla[i][0] * proporcion
      m[i * 3 + 1] = malla[i][1]
      m[i * 3 + 2] = ((malla[i][2] ?? 0) - zMin) / rango
    }
    this.meta = m
    this.act ??= m.slice()
  }

  reiniciar() { this.meta = this.act = null; this.visible = this.revelado = this.barrido = this.previo = 0 }

  /** Avanza la animación: suaviza la malla entre lecturas y mueve el haz. Con `quieto`, conserva la última malla. */
  avanzar(ahora: number, quieto = false) {
    const dt = this.previo ? Math.min(100, ahora - this.previo) : 16
    this.previo = ahora
    this.visible += ((this.meta || quieto ? 1 : 0) - this.visible) * (1 - Math.exp(-dt / 160))
    if (this.meta) {
      const k = 1 - Math.exp(-dt / 55)
      if (this.act) for (let i = 0; i < this.act.length; i++) this.act[i] += (this.meta[i] - this.act[i]) * k
      this.barrido += dt / VUELTA
      this.revelado = Math.max(this.revelado, Math.min(1, this.barrido))
    } else if (!quieto && this.visible < 0.05) { this.revelado = this.barrido = 0; this.act = null }
  }

  /** Posición del haz, de 0 (frente) a 1 (barbilla); va y viene. */
  private get haz() {
    const t = this.barrido % 2
    const x = t < 1 ? t : 2 - t
    return this.barrido < 1 ? x : x * x * (3 - 2 * x)
  }

  private limites(p: Float32Array) {
    let x0 = Infinity, x1 = -Infinity, y0 = Infinity, y1 = -Infinity
    for (let i = 0; i < p.length; i += 3) {
      if (p[i] < x0) x0 = p[i]
      if (p[i] > x1) x1 = p[i]
      if (p[i + 1] < y0) y0 = p[i + 1]
      if (p[i + 1] > y1) y1 = p[i + 1]
    }
    return { x0, x1, y0, y1 }
  }

  /** Malla, nube y haz sobre el video (ajustado con object-fit: cover y en espejo). `progreso` llena el anillo. */
  sobreVideo(c: Trazo, W: number, H: number, video: { w: number; h: number }, progreso: number, centroGuia: number) {
    c.clearRect(0, 0, W, H)
    const quieto = movimiento.matches
    const largo = Math.max(7, Math.min(W, H) * 0.02)
    if (!this.act || this.visible < 0.02) {
      const ry = Math.min(W * 0.46, H * 0.31)
      this.anillo(c, { x: W / 2, y: H * centroGuia, rx: ry * 0.76, ry }, 0, 1, largo, quieto)
      return
    }
    const esc = Math.max(W / video.w, H / video.h)
    const alto = video.h * esc, dx = (W - video.w * esc) / 2, dy = (H - alto) / 2
    const p = new Float32Array(PUNTOS * 3)
    for (let i = 0; i < p.length; i += 3) {
      p[i] = W - (this.act[i] * alto + dx)
      p[i + 1] = this.act[i + 1] * alto + dy
      p[i + 2] = this.act[i + 2]
    }
    const b = this.limites(p)
    const ancho = b.x1 - b.x0, altoC = b.y1 - b.y0
    const haz = quieto ? -1e4 : b.y0 + altoC * this.haz
    const tope = b.y0 + altoC * this.revelado
    const banda = altoC * 0.13

    // Alambre: tenue en todo lo recorrido, brillante junto al haz
    const tenue = new Path2D(), vivo = new Path2D()
    for (const [i, k] of this.aristas) {
      const ym = (p[i * 3 + 1] + p[k * 3 + 1]) / 2
      if (ym > tope) continue
      const t = Math.abs(ym - haz) < banda ? vivo : tenue
      t.moveTo(p[i * 3], p[i * 3 + 1])
      t.lineTo(p[k * 3], p[k * 3 + 1])
    }
    c.lineWidth = Math.max(0.6, ancho / 420)
    c.strokeStyle = `rgba(90,240,190,${0.17 * this.visible})`; c.stroke(tenue)
    c.strokeStyle = `rgba(170,255,222,${0.6 * this.visible})`; c.stroke(vivo)

    this.nube(c, p, tope, haz, banda, Math.max(1.1, ancho / 175), this.visible)
    if (!quieto) this.rayo(c, b.x0 - ancho * 0.12, b.x1 + ancho * 0.12, haz, banda, this.visible)
    this.anillo(c, { x: (b.x0 + b.x1) / 2, y: (b.y0 + b.y1) / 2, rx: Math.min(ancho * 0.7, W * 0.47 - largo), ry: altoC * 0.66 }, progreso, this.visible, largo, quieto)
  }

  /** Nube 3D que gira sobre fondo oscuro. */
  en3D(c: Trazo, W: number, H: number, ahora: number) {
    c.clearRect(0, 0, W, H)
    const quieto = movimiento.matches
    const cx = W / 2, cy = H * 0.47
    const R = Math.min(W * 0.4, H * 0.36)
    c.lineWidth = 1
    for (let i = 1; i <= 4; i++) { // plano de referencia
      c.strokeStyle = `rgba(70,220,190,${0.2 - i * 0.038})`
      c.beginPath(); c.ellipse(cx, cy + R * 1.16, R * 0.4 * i, R * 0.09 * i, 0, 0, Math.PI * 2); c.stroke()
    }
    if (!this.act || this.visible < 0.02) return
    const b = this.limites(this.act)
    const mx = (b.x0 + b.x1) / 2, my = (b.y0 + b.y1) / 2, s = 2 / (b.y1 - b.y0 || 1)
    const fondo = (b.x1 - b.x0) * s * 0.62
    const giro = quieto ? 0.45 : Math.sin(ahora / 1150) * 0.78
    const cabeceo = quieto ? -0.08 : -0.08 + Math.sin(ahora / 1900) * 0.07
    const cg = Math.cos(giro), sg = Math.sin(giro), cc = Math.cos(cabeceo), sc = Math.sin(cabeceo)
    const p = new Float32Array(PUNTOS * 3)
    for (let i = 0; i < p.length; i += 3) {
      const x = -(this.act[i] - mx) * s, y = (this.act[i + 1] - my) * s, z = (this.act[i + 2] - 0.5) * fondo
      const x1 = x * cg + z * sg, z1 = -x * sg + z * cg
      const y1 = y * cc - z1 * sc, z2 = y * sc + z1 * cc
      const per = 4.2 / (4.2 + z2)
      p[i] = cx + x1 * R * per; p[i + 1] = cy + y1 * R * per; p[i + 2] = this.act[i + 2]
    }
    const l = this.limites(p)
    const altoC = l.y1 - l.y0, tope = l.y0 + altoC * this.revelado
    const haz = quieto ? -1e4 : l.y0 + altoC * (0.5 + 0.5 * Math.sin(ahora / 620))
    const malla = new Path2D()
    for (const [i, k] of this.aristas) {
      if ((p[i * 3 + 1] + p[k * 3 + 1]) / 2 > tope) continue
      malla.moveTo(p[i * 3], p[i * 3 + 1]); malla.lineTo(p[k * 3], p[k * 3 + 1])
    }
    c.lineWidth = 0.7; c.strokeStyle = `rgba(80,220,200,${0.16 * this.visible})`; c.stroke(malla)
    this.nube(c, p, tope, haz, altoC * 0.1, Math.max(1.2, R / 95), this.visible)
    if (!quieto) this.rayo(c, cx - R * 1.05, cx + R * 1.05, haz, altoC * 0.08, this.visible * 0.7)
  }

  /** Puntos agrupados por profundidad; crecen y brillan al paso del haz. */
  private nube(c: Trazo, p: Float32Array, tope: number, haz: number, banda: number, t: number, alfa: number) {
    const capas: number[][] = Array.from({ length: TONOS }, () => [])
    const cerca: number[] = []
    const poner = (x: number, y: number, z: number, g: number) => {
      if (y > tope) return
      const d = Math.abs(y - haz) / banda
      if (d < 1) cerca.push(x, y, g * (1.75 - d * 0.7))
      else capas[Math.max(0, Math.min(TONOS - 1, Math.floor(z * TONOS)))].push(x, y, g)
    }
    for (const { a, b, c: d, u, v, w } of this.muestras)
      poner(p[a] * u + p[b] * v + p[d] * w, p[a + 1] * u + p[b + 1] * v + p[d + 1] * w, p[a + 2] * u + p[b + 2] * v + p[d + 2] * w, t * 0.72)
    for (let i = 0; i < p.length; i += 3) poner(p[i], p[i + 1], p[i + 2], t * 1.15)
    const pintar = (l: number[]) => { for (let k = 0; k < l.length; k += 3) c.fillRect(l[k] - l[k + 2] / 2, l[k + 1] - l[k + 2] / 2, l[k + 2], l[k + 2]) }
    c.globalAlpha = 0.86 * alfa
    capas.forEach((l, i) => { c.fillStyle = RAMPA[i]; pintar(l) })
    c.globalAlpha = 0.92 * alfa; c.fillStyle = '#f2fff9'; pintar(cerca)
    c.globalAlpha = 1
  }

  private rayo(c: Trazo, x0: number, x1: number, y: number, banda: number, alfa: number) {
    const r = (x1 - x0) / 2
    const g = c.createRadialGradient(0, 0, 0, 0, 0, r)
    g.addColorStop(0, `rgba(60,255,180,${0.3 * alfa})`); g.addColorStop(0.6, `rgba(60,255,180,${0.12 * alfa})`); g.addColorStop(1, 'rgba(60,255,180,0)')
    c.save(); c.translate(x0 + r, y); c.scale(1, (banda * 1.3) / r); c.fillStyle = g; c.beginPath(); c.arc(0, 0, r, 0, Math.PI * 2); c.fill(); c.restore()
    const l = c.createLinearGradient(x0, 0, x1, 0)
    l.addColorStop(0, 'rgba(120,255,205,0)'); l.addColorStop(0.5, `rgba(235,255,248,${alfa})`); l.addColorStop(1, 'rgba(120,255,205,0)')
    c.fillStyle = l; c.fillRect(x0, y - 1.2, x1 - x0, 2.4)
  }

  /** Anillo de marcas: se llena con lo que ya se comprobó. */
  private anillo(c: Trazo, e: { x: number; y: number; rx: number; ry: number }, progreso: number, alfa: number, largo: number, quieto: boolean) {
    const n = 84
    const pulso = quieto ? 0 : (performance.now() / 34) % n
    c.lineCap = 'round'
    for (let i = 0; i < n; i++) {
      const a = (i / n) * Math.PI * 2 - Math.PI / 2, cs = Math.cos(a), sn = Math.sin(a)
      const lleno = i / n < progreso
      const cola = progreso > 0 ? 0 : Math.max(0, 1 - ((pulso - i + n) % n) / 22)
      const l = lleno ? largo * 1.45 : largo * (0.8 + cola * 0.5)
      c.strokeStyle = lleno ? `rgba(61,245,160,${alfa})` : `rgba(255,255,255,${(0.3 + cola * 0.6) * alfa})`
      c.lineWidth = lleno ? 2.6 : 1.8
      c.beginPath(); c.moveTo(e.x + cs * e.rx, e.y + sn * e.ry); c.lineTo(e.x + cs * (e.rx + l), e.y + sn * (e.ry + l)); c.stroke()
    }
  }
}

/** Ajusta el lienzo a su tamaño en pantalla y devuelve el contexto con medidas en px de CSS. */
export function prepararLienzo(l: HTMLCanvasElement) {
  const d = Math.min(2, devicePixelRatio || 1), W = l.clientWidth, H = l.clientHeight
  if (l.width !== Math.round(W * d) || l.height !== Math.round(H * d)) { l.width = Math.round(W * d); l.height = Math.round(H * d) }
  const c = l.getContext('2d')!
  c.setTransform(d, 0, 0, d, 0, 0)
  return { c, W, H }
}
