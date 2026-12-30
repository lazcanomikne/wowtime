# Verificación facial al registrar asistencia

Al registrar entrada o salida desde la app, en celular o computadora, el colaborador verifica su rostro con la cámara. Desde el 30 de diciembre de 2026 es la regla general.

## Reglas vigentes (30 de diciembre de 2026)
- **Obligatorio por omisión:** todos los esquemas que permiten la app exigen rostro. La migración `RostroObligatorio` lo activa en los existentes. RH puede exceptuar a una persona en su esquema; las terminales y el registro manual de RH no cambian.
- **Primera vez:** la pantalla de checar muestra el aviso, pide el consentimiento y registra el rostro ahí mismo.
- **Mientras RH revisa:** ya se puede checar, si el rostro coincide con el registro enviado. La checada queda "por confirmar" (`SimilitudRostro` con valor y `RostroVerificado` vacío). Al aprobar pasa a verificada; al rechazar, a no verificada. RH lo ve con un sello en Asistencia.
- **Un solo gesto:** al terminar el escaneo se registra la checada; no hay un segundo botón.
- **Escáner (`componentes/rostro/escaner.ts`):** dibuja los 468 puntos reales que calcula el modelo, con color según su profundidad. **No es LiDAR:** la profundidad se estima desde la cámara normal; una página web no tiene acceso al sensor.
- **Límites:** el parpadeo y el filtro contra fotos frenan una foto impresa o en pantalla, pero no garantizan detener un video de la persona. La prueba de vida la hace el equipo de quien checa. No equivale a un lector biométrico certificado.

Donde el resto del documento diga "aprobado" como requisito para checar, aplican estas reglas.

## Cómo funciona

1. **Registro (una vez).**
   - El colaborador entra a **Perfil → Verificación facial**, lee el aviso de privacidad y marca su consentimiento expreso.
   - Después se toma el registro con la cámara frontal.
2. **Revisión de RH.**
   - El registro queda *Pendiente de revisión* y llega una notificación a Recursos Humanos.
   - RH abre **Ficha del colaborador → Datos laborales → Verificación facial**, confirma que la foto es de la persona y aprueba o rechaza con un motivo.
   - Nadie puede revisar su propio registro.
3. **Checada.**
   - Si el esquema de trabajo tiene **"Requiere verificación facial"**, la pantalla Registrar asistencia pide "Verificar mi rostro" antes de confirmar.
   - La foto de la verificación queda como evidencia de la checada.

En el teléfono, la librería [@vladmandic/human](https://github.com/vladmandic/human) (licencia MIT, versión 3.3.6) hace lo siguiente:

- **Detección:** hay un solo rostro, centrado y de frente.
- **Prueba de vida:**
  - Pide parpadear.
  - Usa los modelos *antispoof* y *liveness* para distinguir a una persona de una foto o una pantalla.
- **Patrón facial:** calcula un descriptor de 1024 números con el modelo *faceres*.

El servidor guarda el patrón aprobado y decide en cada checada:

- **Comparación:** usa la misma fórmula de similitud que la librería (`ServicioRostro.Similitud`).
- **Umbral:** el mínimo es el parámetro **`asistencia.similitud_rostro_minima`** (55 % por omisión), en Configuración → Parámetros.
- **Si no coincide, o no se confirmó la prueba de vida:**
  - La checada se rechaza.
  - El intento queda en la bitácora del colaborador ("Verificación facial fallida").
- **Si coincide:** el registro guarda `SimilitudRostro` y `RostroVerificado`.

## Requisitos

- **HTTPS.** Los navegadores solo dan acceso a la cámara y a la ubicación con conexión segura, o en `localhost`. En Vercel ya se cumple.
- **Primera descarga.** La primera vez el teléfono descarga unos 13 MB: la librería y los modelos. El service worker los guarda y las siguientes veces cargan sin descarga.
- **Origen de los modelos.**
  - Los modelos no se versionan.
  - `scripts/modelos-rostro.mjs` los copia de `node_modules/@vladmandic/human/models` a `public/modelos/human/` antes de `npm run dev` y de `npm run build`.

## Datos biométricos y privacidad

El patrón facial y la foto de referencia son **datos personales sensibles**. Se tratan así:

- **Consentimiento:** antes de registrar se pide el consentimiento expreso, y se guardan la fecha y la versión del aviso (`ServicioRostro.VersionAviso`).
  - **El texto del aviso** está en `ServicioRostro.TextoAviso`. **Conviene que lo revise el área legal** y lo ajuste al aviso de privacidad integral de la empresa.
  - **Si cambia el texto**, sube la versión: quien se registre después aceptará la nueva.
- **Qué sale del teléfono:** solo el patrón numérico y la foto. El video no.
- **Retiro del consentimiento:** el colaborador puede retirarlo en su perfil. Se borran el patrón y la foto de referencia.
- **Rechazo:** si RH rechaza el registro, se borran el patrón y la foto, y queda el motivo.
- **Baja:** al dar de baja a un colaborador se borran sus datos biométricos.
- **Eliminación por RH:** RH puede eliminar el registro en cualquier momento.
- **Uso único:** no se usa con otra finalidad ni se comparte.

## Activarlo para un colaborador

En **Colaboradores → Editar → Esquema de trabajo**, marca **"Requiere verificación facial al registrar desde la app"**. Mientras su registro no esté aprobado, la app le indicará que lo haga y no le permitirá checar desde el teléfono.

El lector facial de InovaOS sigue funcionando aparte. Sus checadas se importan como hasta ahora.

## API

| Método | Ruta | Quién |
|---|---|---|
| GET | `/api/v1/rostro/mio` | Colaborador: estado y aviso vigente |
| POST | `/api/v1/rostro/mio` | Colaborador: registrar o rehacer, con `aceptaAviso` y `versionAviso` |
| DELETE | `/api/v1/rostro/mio` | Colaborador: retirar el consentimiento |
| GET | `/api/v1/colaboradores/{id}/rostro` | RH: registro con foto |
| POST | `/api/v1/colaboradores/{id}/rostro/aprobar` | RH, que no sea la misma persona |
| POST | `/api/v1/colaboradores/{id}/rostro/rechazar` | RH, con `motivo` |
| DELETE | `/api/v1/colaboradores/{id}/rostro` | RH |

`POST /api/v1/asistencia/registros` acepta además `rostro: { descriptor, modelo, vivo }`. Los códigos de error nuevos son:

- `rostro_sin_registro`
- `rostro_requerido`
- `rostro_no_coincide`
- `rostro_sin_vida`
- `rostro_modelo`
- `aviso_requerido`

## Pruebas

- **Back:** `VerificacionFacialTests` cubre el consentimiento, la revisión de RH, la coincidencia y el rechazo, y el retiro. Usa patrones sintéticos.
- **Flujo completo:** `e2e/rostro.spec.ts` y `e2e/recorridos.spec.ts` registran y checan con un rostro sintético (una máscara matemática que solo existe en la prueba), y comprueban que otra cara se rechaza.
- **Navegador:** `e2e/rostro.spec.ts` usa la cámara simulada de Chromium y comprueba que la librería y los modelos cargan y analizan el video.
- **Lo que no se automatiza:** no se descargan fotos de personas, así que la coincidencia con un rostro real se valida en un teléfono.
