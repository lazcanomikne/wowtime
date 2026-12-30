# Decisiones

Decisiones tomadas por cuenta propia durante la construcción. Las "Decisiones ya tomadas" del encargo (1 a 28) se aplican tal cual y no se repiten aquí salvo para explicar cómo se implementaron.

## Stack

| Capa | Elección | Motivo |
| --- | --- | --- |
| Back | ASP.NET Core 10 (LTS vigente, soporte hasta nov. 2028) con controladores | Corre nativo en IIS con el ASP.NET Core Module V2 que ya está instalado en el servidor, y en local con `dotnet run`. |
| Acceso a datos | EF Core 10 + Npgsql 10, migraciones en `backend/WowTime.Api/Data/Migraciones` | Migraciones versionadas en el repositorio y tipos nativos de PostgreSQL (arreglos para días de descanso, tipos de solicitud, sucursales). |
| Base de datos | PostgreSQL 18 | Ya instalado en el servidor. Instancia propia en el puerto 5433 (ver BLOQUEOS). |
| Documentación API | Swashbuckle (OpenAPI 3) con interfaz en `/api/docs` | Interfaz navegable y comentarios XML de cada endpoint. |
| Excel | ClosedXML | Genera `.xlsx` sin Office instalado. |
| Front | Vue 3 + Vite + TypeScript + vue-router + Pinia + vite-plugin-pwa | Una sola PWA instalable que sirve a RH, colaborador y móvil; se publica estática en Vercel. |
| Mapa | Leaflet con teselas de OpenStreetMap | No requiere llave de pago. |
| Lectura de QR | jsQR sobre el video de la cámara | Funciona en cualquier navegador con `getUserMedia`, sin dependencias nativas. |
| Pruebas | xUnit (reglas y API contra `wowtime_test`) y Playwright (punta a punta) | |

## Arquitectura

- **Un solo proyecto de API** (`WowTime.Api`) con carpetas `Domain`, `Data`, `Services`, `Controllers` e `Infra`. Las reglas puras (días hábiles, geocerca, QR, vigencias) viven en `Services/Reglas.cs` sin base de datos, para probarlas aisladas.
- **Errores con formato único**: `{ "error": { "codigo", "mensaje", "detalles" } }`, siempre en español, incluidos 401, 403, 404, 422 de validación y 500.
- **Permisos en el servidor**: cada endpoint declara `[Permiso(...)]`. Los roles agrupan permisos en la tabla `RolPermisos`, editable en Configuración → Roles. El token lleva roles, permisos y sucursales; los cambios aplican al renovar la sesión (15 minutos como máximo).
- **Alcance por sucursal**: cada consulta pasa por `UsuarioActual.Alcance(...)`. RH ve solo sus sucursales; el permiso `sucursales.todas` (Administrador) ve todas. Supervisores y gerentes ven a sus subordinados directos e indirectos; el colaborador, solo a sí mismo.
- **Llaves de API**: encabezado `X-Api-Key: <prefijo>.<secreto>`. Se guarda solo el hash SHA-256. Cada llave tiene su propia lista de permisos y sucursales.
- **Tokens**: acceso JWT de 15 minutos y renovación de 14 días con rotación (cada renovación revoca el anterior). Se guardan hasheados.
- **Archivos**: fuera de la carpeta pública (`Archivos__Ruta`). Se sirven solo por `GET /api/v1/archivos/{id}/contenido`, que exige sesión o un **enlace firmado** (HMAC, caducidad de 30 a 120 minutos) que la API emite únicamente a usuarios con sesión. Se usa así porque las etiquetas `<img>` no envían el encabezado `Authorization`.
- **Tiempo real**: canal SSE `GET /api/v1/eventos/sucursal/{id}` (el token va en la query porque `EventSource` no admite encabezados). El dashboard recarga indicadores y gráfica al recibir eventos.
- **Tareas programadas**: `TrabajadorTareas` las ejecuta al arrancar y cada hora; todas son idempotentes (claves únicas en notificaciones, tabla `EjecucionesTarea`). Además existe `POST /api/v1/tareas/ejecutar` para llamarlas desde el Programador de tareas de Windows con una llave de API, así no dependen de que IIS tenga el sitio despierto.
- **Hora oficial**: toda checada la fecha el servidor en la zona horaria de la sucursal (`America/Monterrey` por omisión).

## Reglas de negocio (interpretaciones propias)

1. **Gerente en la ruta de aprobación**: si el solicitante tiene reportes directos (es supervisor), "Gerente" es su jefe directo; si no, es el jefe de su supervisor. Así la ruta de Ana Lucía Martínez resulta Carlos Méndez → Recursos Humanos, como pide la decisión 5.
2. **Paso de Recursos Humanos**: lo puede decidir cualquier usuario con rol RH de la sucursal, excepto el solicitante y quien decidió un paso previo (aunque haya sido por delegación). Si no hay otro usuario de RH, se permite y se guarda la nota en la bitácora de la solicitud (decisión 6).
3. **Delegaciones**: se evalúan al momento de decidir, no al crear la solicitud. Si una delegación termina antes, los pendientes regresan solos al titular.
4. **Incapacidades**: no son solicitudes con aprobación; las captura RH con su folio y bloquean traslapes. Aparecen en rojo en el calendario.
5. **Incidencias**: el colaborador las justifica y eso crea una solicitud del tipo "Incidencia de asistencia" que sigue la regla de incidencias (supervisor directo). El supervisor o RH también pueden resolverlas directamente desde la bandeja de incidencias.
6. **Cierre diario**: a partir de las 23:00 locales (parámetro) se generan faltas para quien no registró entrada en un día laborable, y "salida omitida" para quien entró y no salió. Se cierran también hasta 7 días atrás si el sitio estuvo apagado.
7. **Cobertura**: miembros programados ese día (según su turno) que no están ausentes (vacaciones o permisos aprobados, incapacidades) entre miembros programados. Las solicitudes pendientes se muestran en el detalle, pero no bajan el porcentaje.
8. **Saldos**: se otorgan por aniversario con la tabla de la política (demostración: 20 días de 1 a 5 años, con piso de ley validado al editar) y vencen a los 12 meses. Al enviar se comprometen, al aprobar se consumen y al rechazar o cancelar se liberan, siempre consumiendo primero el periodo que vence antes. Cada movimiento queda en `MovimientosSaldo`.
9. **"Días que vencen"** en Tu saldo disponible: días disponibles del periodo con fecha límite más cercana, y el mes de esa fecha.
10. **Organigrama por sucursal**: los conteos de reportes directos se calculan dentro de la sucursal mostrada. La raíz de la empresa es el puesto con nivel 1 (Dirección general); cualquier otro colaborador sin supervisor aparece en la alerta "sin supervisor asignado".
11. **Número de colaborador**: prefijo configurable (`WC-`) más consecutivo de 4 dígitos.
12. **Terminal física**: el endpoint `POST /api/v1/terminal/registros` acepta número de colaborador y, opcionalmente, PIN, autenticado con la llave del dispositivo (`X-Device-Key`). El modo quiosco web exige PIN.

## Datos de demostración

- Personas de los mockups unificadas en un solo juego de datos (inconsistencia 11): Ana Lucía Martínez es Supervisora de Limpieza del Equipo Norte; Sofía Herrera, Jorge López y Diego Ramírez son Personal de Limpieza bajo ella; Carolina Guajardo es Dirección general (rol Administrador); Mariana Torres y Daniel Ramírez son de Recursos Humanos.
- Para llegar a 160 en Monterrey se agregaron tres supervisores más bajo Carlos Méndez (Andrea Ruiz, Verónica Castro y Ricardo Solís), con su personal. Por eso Carlos tiene más de 1 reporte directo en el organigrama.
- La asignación temporal de Ana Lucía es "Home office" por "Remodelación del área de supervisión" (corrige la inconsistencia 4) y no se traslapa con su solicitud de vacaciones.
- El comando de semilla genera asistencia de los últimos 45 días y del día de hoy **hasta la hora en que se ejecuta**. Para ver el dashboard "vivo" conviene cargarla en horario laboral.

## Interfaz

1. **Un solo menú** armado con los permisos. RH y Administrador ven los 8 módulos del mockup; su propio autoservicio (Mi asistencia, Mis vacaciones, Mi expediente, Bandeja de aprobaciones, Mis invitados) está en el menú de usuario para no alterar el menú del diseño. Supervisores y gerentes ven, además de las 4 opciones del colaborador, **Aprobaciones**, **Mi equipo** y **Reportes** (decisión 9 y matriz de permisos); por eso el menú de Ana Lucía tiene más opciones que en `Solicitud_de_Vacaciones.png`.
2. **Recepción** usa el portal de autoservicio con **Control de acceso** y **Visitantes**; en teléfono la segunda pestaña de la barra inferior es "Acceso" en lugar de "Asistencia".
3. **Barra inferior** solo para quien no es de RH y está en un teléfono (< 768 px). RH en teléfono conserva el menú lateral como cajón.
4. **Búsqueda de personas para no RH**: el listado de colaboradores respeta el alcance (un colaborador solo se ve a sí mismo), así que la cobertura, el delegado y el anfitrión se eligen con `GET /solicitudes/companeros` y `GET /aprobaciones/delegados` (compañeros activos de sus sucursales, sin datos sensibles).
5. **Organigrama**: por omisión se despliegan la raíz y los nodos con hasta 3 reportes directos; el árbol se centra y el zoom se ajusta para que quepa. Los demás se abren con su etiqueta de reportes o con "Expandir todo". Hijos ordenados de menos a más reportes (Mariana Torres a la izquierda, como en el mockup).
6. **Filtro de mes de Vacaciones**: el mes del encabezado y las flechas del calendario de equipo están sincronizados (una sola fuente de verdad del periodo).
7. **Campos de fecha** con formato `dd/mm/aaaa` propio (no el del navegador) y hora en formato de 24 h en intervalos de 15 minutos.
8. **Ruta en móvil**: "Revisará: Gerente → RH" se arma con las etiquetas de los pasos que calcula el servidor; en web se muestran nombre y puesto de cada aprobador.
9. **Control de acceso**: lee el QR con la cámara (jsQR) y acepta el contenido o el código escrito. La salida se registra con el mismo QR o con el botón "Registrar salida" de la lista "Dentro ahora".
10. **Quiosco web**: la llave del dispositivo se guarda en el navegador de la tableta (`localStorage`) y se valida contra la API; si se revoca, regresa a la pantalla de configuración.
11. **Sin conexión**: el service worker guarda las lecturas de la API (red primero, caché como respaldo) y las teselas del mapa, así la app abre con los últimos datos. Registrar asistencia exige conexión y lo indica en pantalla.

## Pruebas y verificación visual

1. **Pruebas del back**: xUnit con `WebApplicationFactory` contra `wowtime_test`, que se borra y se recarga con la semilla en cada corrida.
2. **Punta a punta**: Playwright levanta su propia API (puerto 5081, base `wowtime_test`) y su propio front (5174), así no dependen ni alteran el entorno de desarrollo.
3. **Reloj simulado (solo demostración)**: la variable `Reloj__Simular=AAAA-MM-DDTHH:mm:ss` desplaza la hora del servidor. Se usa únicamente para las capturas (12:15 de hoy), para que el dashboard se vea "vivo" aunque se generen de madrugada. El token JWT siempre usa el reloj real. Nunca se activa en producción.
4. **Datos de demostración**: María Fernández nunca tiene registro del día (para la prueba de entrada y salida); nadie cumple aniversario laboral el día de la carga y ningún saldo de demostración queda negativo.

## Integración con InovaOS (17 de noviembre de 2026)

Contrato y detalle en `docs/INTEGRACION_INOVAOS.md`.

1. **Actuar como:** `X-Actuar-Como` solo se acepta con una llave que tenga `integracion.inovaos`, y solo en `/api/v1/integracion/inovaos/*`. El usuario se busca por el correo de su usuario o el de su ficha, sin distinguir mayúsculas. La bitácora guarda al usuario real y el canal "InovaOS" (columna nueva `Canal`).
2. **El permiso `integracion.inovaos` no se asigna a ningún rol**, ni siquiera a Administrador: es solo para llaves.
3. **Permisos de valor fijo:** son `TipoPermiso` con `Clave` (PERMIT_3H, PERMIT_5H, PERMIT_DAY), `DiasDescuento` (0.3, 0.5, 1) y `Parcial` (los de horas). Descuentan del saldo de vacaciones como en InovaOS. Los parciales perdonan el retardo y no cubren la jornada.
4. **Canje de días:** es el tipo nuevo `CanjeDias`. Consume saldo, no ocupa calendario ni cuenta para traslapes y sigue la regla de aprobación de vacaciones.
5. **`Solicitud.Descuento`:** guarda lo que se resta del saldo. Si es nulo, aplica la regla anterior: vacaciones descuentan sus días hábiles y lo demás 0.
6. **"No registra asistencia":** es una opción nueva del esquema de trabajo. A quien la tiene no se le generan faltas. La migración la pone a quien no tiene número en el lector.
7. **Salida omitida configurable** (`asistencia.exigir_salida`): en InovaOS casi todos checan solo al llegar.
8. **Periodos de InovaOS:** el periodo N corresponde al saldo de N−1 años cumplidos, con la fecha límite de InovaOS.
9. **Sin jefe en InovaOS:** se asigna a Dirección General, porque InovaOS hacía aprobar a Dirección.
10. **Días festivos:** WOW! Time sí descuenta los festivos oficiales de los días hábiles; InovaOS no lo hacía porque su tabla está vacía. Se conserva la regla de WOW! Time porque WOW! Time es ahora la fuente de verdad.
11. **Migración de prueba:** se corrió en una base local aparte (`wowtime_inova`, en la instancia propia del proyecto), no en la de demostración.

## Verificación facial (17 de noviembre de 2026)

1. **Análisis en el teléfono, decisión en el servidor:** la librería @vladmandic/human (MIT) detecta el rostro, hace la prueba de vida y calcula el patrón en el navegador; el servidor guarda el patrón aprobado y compara con la misma fórmula. Así no se envía video y la decisión no depende del teléfono.
2. **Aprobación de RH:** un registro nuevo no sirve para checar hasta que RH confirma que la foto es de la persona. Evita que alguien registre la cara de otro.
3. **Umbral configurable:** `asistencia.similitud_rostro_minima`, 55 % por omisión (la librería sugiere 50 % para su modelo faceres).
4. **Datos sensibles:** consentimiento expreso con versión del aviso; se borran al retirar el consentimiento, al rechazar el registro y en la baja.
5. **Modelos servidos por la app:** se copian del paquete npm a `public/modelos/human` en cada build; no dependen de un CDN externo.
6. **Opcional por colaborador:** se exige con "Requiere verificación facial" en el esquema de trabajo; el lector facial de InovaOS sigue funcionando aparte.

## Empresa de demostración (29 de diciembre de 2026)

1. **Semilla aparte:** `demo` carga la empresa de 50 personas (`SemillaEmpresa`). La semilla de limpieza (`semilla`) se conserva porque las pruebas automáticas dependen de ella.
2. **Base `wowtime`:** es la de demostración. Los datos reales siguen en `wowtime_inova` y no se tocan. La demo anterior quedó respaldada en `C:\Desarrollo\wowtime-data\respaldos`.
3. **Mismas reglas:** la asistencia ficticia se calcula con la jornada real del sistema (turno, festivos, vacaciones, asignaciones), así que nadie checa ni tiene falta estando ausente.
4. **Integración apagada en la demo:** con InovaOS activo se mezclarían personas reales con ficticias.

## Versión para celular, perfil y notificaciones (30 de diciembre de 2026)

1. **Un solo enlace, dos versiones:** el equipo decide al abrir. Teléfono (táctil, sin ratón y con el lado corto de menos de 600 px) usa la versión con Framework7; computadora y tableta usan la de siempre. Angostar la ventana o girar el teléfono no cambia de versión. En Perfil se puede pasar a la de computadora y regresar.
2. **Framework7 solo para la estructura:** página, hojas, listas y jalar para actualizar. Las rutas, permisos y pantallas siguen en vue-router; no se duplicó la lógica. Se descarga únicamente en teléfonos.
3. **Menú flotante propio:** se dibujó aparte de la barra de Framework7 porque esa no abría opciones sin ruta (Menú) al tocar. La burbuja sigue al dedo. Si el equipo no soporta desenfoque o pide menos transparencia, el menú se vuelve sólido.
4. **Actualización sin reinstalar:** la app busca versión nueva al abrir, al volver a primer plano y cada 15 minutos. La aplica sola al cambiar de pantalla o al quedar en segundo plano, nunca con un formulario a medias; mientras tanto muestra "Hay una versión nueva · Actualizar".
5. **Push estándar (VAPID):** sin Firebase ni servicios de terceros propios. El contenido va cifrado hasta el teléfono. Solo se aceptan destinos de los servicios de los navegadores conocidos.
6. **Permisos con un toque:** la ubicación y las notificaciones se piden desde un botón, una sola vez al entrar, y luego desde Perfil. La ubicación se lee solo al checar; no hay seguimiento.
7. **Apariencia en la cuenta:** automática, clara u oscura; se aplica en todos los equipos de la persona.
8. **Sesiones a distancia:** cerrar un equipo revoca su renovación. El acceso que ya tenía dura hasta 15 minutos.

9. **Checar con el rostro es la regla (30 de diciembre de 2026):** aplica en celular y computadora. Se permite checar mientras RH revisa el registro para no detener a la gente el primer día; esas checadas quedan por confirmar.
10. **Escaneo con datos reales:** la malla, la nube 3D y las lecturas salen del análisis del rostro, no son una animación de adorno. No se anuncia como LiDAR porque no usa ese sensor.
