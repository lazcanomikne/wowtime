import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router'
import { useSesion } from '@/stores/sesion'
import { tokens } from '@/api'
import { esTelefono } from '@/utils/dispositivo'

const paginas = import.meta.glob('./paginas/**/*.vue')
const p = (f: string) => {
  return () => {
    const c = paginas[`./paginas/${f}.vue`]
    return c ? (c() as Promise<any>) : Promise.reject(new Error(`Falta la página ${f}`))
  }
}

/** Misma dirección, pantalla propia de cada versión: celular o computadora. */
const segun = (celular: string, computadora: string) => p(esTelefono ? celular : computadora)

/** meta.captura: hay datos a medio escribir; no se recarga para actualizar. meta.refresca: se puede jalar para actualizar.
 *  meta.permisos: se necesita al menos uno. meta.publica: sin sesión. meta.movil: pantalla interna móvil (flecha y título). */
const rutas: RouteRecordRaw[] = [
  { path: '/login', component: p('publico/Login'), meta: { publica: true, titulo: 'Iniciar sesión' } },
  { path: '/recuperar', component: p('publico/Recuperar'), meta: { publica: true, titulo: 'Recuperar contraseña' } },
  { path: '/restablecer', component: p('publico/Restablecer'), meta: { publica: true, titulo: 'Nueva contraseña' } },
  { path: '/qr/:codigo', component: p('publico/QrPublico'), meta: { publica: true, titulo: 'Invitación' } },
  { path: '/quiosco', component: p('publico/Quiosco'), meta: { publica: true, titulo: 'Quiosco de asistencia' } },
  {
    path: '/', component: () => (esTelefono ? import('./celular/MarcoCelular.vue') : import('./layout/Marco.vue')),
    children: [
      { path: '', component: segun('movil/InicioMovil', 'Inicio'), meta: { titulo: 'Inicio', menu: 'inicio', movil: true, tab: 'inicio', refresca: true } },
      { path: 'resumen', component: p('rh/Dashboard'), meta: { titulo: 'Resumen', menu: 'inicio', permisos: ['dashboard.ver'], refresca: true } },
      // Colaboradores
      { path: 'colaboradores', component: p('colaboradores/Lista'), meta: { movil: true, refresca: true, titulo: 'Colaboradores', menu: 'colaboradores', permisos: ['colaboradores.ver', 'equipo.ver'] } },
      { path: 'colaboradores/nuevo', component: p('colaboradores/Formulario'), meta: { captura: true, titulo: 'Agregar colaborador', menu: 'colaboradores', permisos: ['colaboradores.editar'] } },
      { path: 'colaboradores/:id/editar', component: p('colaboradores/Formulario'), meta: { captura: true, titulo: 'Editar colaborador', menu: 'colaboradores', permisos: ['colaboradores.editar'] } },
      { path: 'colaboradores/:id', component: p('colaboradores/Ficha'), meta: { titulo: 'Ficha de colaborador', menu: 'colaboradores', permisos: ['colaboradores.ver', 'equipo.ver'] } },
      // Asistencia
      { path: 'asistencia', component: p('asistencia/Asistencia'), meta: { titulo: 'Asistencia', menu: 'asistencia', permisos: ['asistencia.gestionar'] } },
      { path: 'mi-asistencia', component: p('autoservicio/MiAsistencia'), meta: { refresca: true, titulo: 'Mi asistencia', menu: 'mi-asistencia', permisos: ['asistencia.registrar'], movil: true } },
      { path: 'm/asistencia', component: p('movil/RegistrarAsistencia'), meta: { captura: true, titulo: 'Registrar asistencia', menu: 'mi-asistencia', permisos: ['asistencia.registrar'], movil: true, tab: 'asistencia' } },
      // Vacaciones y solicitudes
      { path: 'vacaciones', component: p('vacaciones/Vacaciones'), meta: { titulo: 'Vacaciones', menu: 'vacaciones', permisos: ['vacaciones.gestionar'] } },
      { path: 'solicitudes/:id', component: p('vacaciones/DetalleSolicitud'), meta: { refresca: true, titulo: 'Detalle de solicitud', menu: 'vacaciones', movil: true, tab: 'solicitudes' } },
      { path: 'mis-vacaciones', component: segun('movil/SolicitarVacacionesMovil', 'autoservicio/MisVacaciones'), meta: { captura: true, titulo: 'Solicitar vacaciones', menu: 'mis-vacaciones', permisos: ['solicitudes.crear'], movil: true, tab: 'solicitudes' } },
      { path: 'm/vacaciones', component: segun('movil/SolicitarVacacionesMovil', 'autoservicio/MisVacaciones'), meta: { captura: true, titulo: 'Solicitar vacaciones', menu: 'mis-vacaciones', permisos: ['solicitudes.crear'], movil: true, tab: 'solicitudes' } },
      { path: 'mis-solicitudes', component: p('autoservicio/MisSolicitudes'), meta: { refresca: true, titulo: 'Solicitudes', menu: 'mis-vacaciones', permisos: ['solicitudes.crear'], movil: true, tab: 'solicitudes' } },
      { path: 'mis-solicitudes/:id', redirect: to => `/solicitudes/${to.params.id}` },
      { path: 'solicitar-permiso', component: p('autoservicio/SolicitarPermiso'), meta: { captura: true, titulo: 'Solicitar permiso', menu: 'mis-vacaciones', permisos: ['solicitudes.crear'], movil: true, tab: 'solicitudes' } },
      { path: 'aprobaciones', component: p('aprobaciones/Bandeja'), meta: { refresca: true, titulo: 'Aprobaciones', menu: 'aprobaciones', permisos: ['aprobaciones.decidir'], movil: true, tab: 'solicitudes' } },
      { path: 'mi-equipo', component: p('autoservicio/MiEquipo'), meta: { refresca: true, titulo: 'Mi equipo', menu: 'mi-equipo', permisos: ['equipo.ver'], movil: true } },
      // Visitantes
      { path: 'visitantes', component: p('visitantes/Visitantes'), meta: { movil: true, refresca: true, titulo: 'Visitantes', menu: 'visitantes', permisos: ['visitantes.ver'] } },
      { path: 'visitantes/:id', component: p('visitantes/DetalleVisitante'), meta: { titulo: 'Detalle de visitante', menu: 'visitantes', movil: true } },
      { path: 'control-acceso', component: p('visitantes/ControlAcceso'), meta: { movil: true, captura: true, titulo: 'Control de acceso', menu: 'control-acceso', permisos: ['visitantes.acceso'] } },
      { path: 'm/invitado', component: p('movil/RegistrarInvitado'), meta: { captura: true, titulo: 'Registrar invitado', menu: 'mis-invitados', permisos: ['visitantes.registrar'], movil: true, tab: 'inicio' } },
      { path: 'mis-invitados', component: p('autoservicio/MisInvitados'), meta: { refresca: true, titulo: 'Mis invitados', menu: 'mis-invitados', permisos: ['visitantes.registrar'], movil: true } },
      // Expedientes
      { path: 'expedientes', component: p('expedientes/Expedientes'), meta: { titulo: 'Expedientes', menu: 'expedientes', permisos: ['expedientes.gestionar'] } },
      { path: 'mi-expediente', component: p('autoservicio/MiExpediente'), meta: { refresca: true, titulo: 'Mi expediente', menu: 'mi-expediente', permisos: ['expediente.propio'], movil: true } },
      // Reportes
      { path: 'reportes', component: p('reportes/Reportes'), meta: { titulo: 'Reportes', menu: 'reportes', permisos: ['reportes.sucursal', 'reportes.equipo'] } },
      // Configuración
      { path: 'configuracion', component: p('configuracion/Configuracion'), meta: { titulo: 'Configuración', menu: 'configuracion', permisos: ['organizacion.gestionar', 'catalogos.gestionar', 'aprobaciones.configurar', 'usuarios.gestionar', 'llavesapi.gestionar', 'sistema.configurar'] } },
      { path: 'configuracion/organizacion', component: p('configuracion/Organizacion'), meta: { captura: true, titulo: 'Organización y aprobaciones', menu: 'configuracion', permisos: ['organizacion.gestionar', 'aprobaciones.configurar'] } },
      { path: 'configuracion/:seccion', component: p('configuracion/Seccion'), meta: { captura: true, titulo: 'Configuración', menu: 'configuracion', permisos: ['catalogos.gestionar', 'usuarios.gestionar', 'llavesapi.gestionar', 'sistema.configurar', 'vacaciones.gestionar', 'aprobaciones.configurar'] } },
      // Marco
      { path: 'perfil', component: segun('movil/PerfilMovil', 'Perfil'), meta: { titulo: 'Perfil', menu: 'perfil', movil: true, tab: 'perfil' } },
      { path: 'notificaciones', component: p('Notificaciones'), meta: { refresca: true, titulo: 'Notificaciones', menu: 'notificaciones', movil: true } },
      { path: 'buscar', component: p('Buscar'), meta: { titulo: 'Búsqueda', menu: 'buscar' } },
    ]
  },
  { path: '/:pathMatch(.*)*', component: p('NoEncontrado'), meta: { publica: true, titulo: 'No encontrado' } }
]

const router = createRouter({ history: createWebHistory(), routes: rutas, scrollBehavior(a, b, guardada) {
  if (!esTelefono) return a.hash && a.path === b.path ? false : guardada ?? { top: 0 }
  // En la versión para celular se desplaza la página de Framework7, no la ventana
  const el = document.querySelector('.pagina-cel > .page-content')
  if (el && a.path !== b.path) el.scrollTop = guardada ? alturas.get(a.fullPath) ?? 0 : 0
  return false
} })
const alturas = new Map<string, number>()
if (esTelefono) router.beforeEach((_a, b) => { alturas.set(b.fullPath, document.querySelector('.pagina-cel > .page-content')?.scrollTop ?? 0) })
// Si se publicó otra versión y un archivo de esta ya no existe, se abre la nueva en la misma dirección
router.onError((e, to) => {
  if (!/dynamically imported module|Importing a module|Unable to preload/i.test(String(e?.message))) return
  try { if (Date.now() - Number(sessionStorage.getItem('wt.recarga')) < 20_000) return; sessionStorage.setItem('wt.recarga', String(Date.now())) } catch { return }
  window.location.assign(to.fullPath)
})

router.beforeEach(async to => {
  const s = useSesion()
  if (to.meta.publica) return true
  if (!tokens.leer()) return { path: '/login', query: to.fullPath !== '/' ? { r: to.fullPath } : undefined }
  if (!s.me) { try { await s.cargar() } catch { return { path: '/login' } } }
  if (!s.me) return { path: '/login' }
  const req = to.meta.permisos as string[] | undefined
  if (req && !s.tiene(...req)) return { path: '/' }
  return true
})
router.afterEach(to => { document.title = to.meta.titulo ? `${to.meta.titulo} · WOW! Time` : 'WOW! Time' })

export default router
