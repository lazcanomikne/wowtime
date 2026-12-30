# Empresa de demostración

**Grupo Altamira (Demo)** es una empresa ficticia de 50 colaboradores, 11 departamentos y 3 sucursales. Las personas, correos, teléfonos, CURP y documentos son inventados.

## Cargar o reiniciar

```powershell
cd C:\Desarrollo\SASWOWTIME; .\iniciar.ps1 -Demo
```

Borra la base de demostración, carga la empresa con fechas de hoy y arranca el sistema. Tarda cerca de un minuto. Conviene hacerlo antes de cada presentación. La API corre en IIS y puede seguir encendida; si el front local ya ocupa el puerto 5173, primero hay que cerrarlo.

La demo pública (`https://wowtime.inovatech.com.mx`) no necesita `iniciar.ps1`: usa la API de IIS. Ese script solo hace falta para recargar los datos o usar el front local en `http://localhost:5173`.

El comando se detiene sin borrar nada si la base conectada tiene datos reales migrados de InovaOS.

## Cuentas

Contraseña de todas: la de `Demo__Password` en `backend/WowTime.Api/.env`; si está vacía, `WowTime2026!`, que es pública y solo sirve en la red local. Para cambiarla sin recargar los datos: editar `Demo__Password` y correr `dotnet bin/local/WowTime.Api.dll demo --contrasena` desde `backend/WowTime.Api` (después de un `iniciar.ps1`, que lo compila). PIN del quiosco: `1234`. Las 50 personas pueden iniciar sesión con `nombre.apellido@wowtime.mx`, sin acentos; por ejemplo `julian.ponce@wowtime.mx`.

| Perfil | Correo | Persona | Qué mostrar |
| --- | --- | --- | --- |
| Dirección (administrador) | `direccion@wowtime.mx` | Regina Villaseñor, Directora General | Resumen, organigrama, reportes de todas las sucursales |
| Administrador del sistema | `admin@wowtime.mx` | Andrés Lozano, Gerente de Tecnología | Configuración, usuarios, dispositivos |
| Recursos Humanos | `rh@wowtime.mx` | Marcela Quintanilla, Gerente de RH | Resumen, 6 solicitudes en el paso de RH, expedientes |
| Recursos Humanos (2.º) | `ivan.bustamante@wowtime.mx` | Iván Bustamante, Generalista | Decide lo que Marcela ya aprobó como jefa (Ximena Olvera) |
| Gerente | `gerente@wowtime.mx` | Arturo Cavazos, Gerente de Operaciones | 3 solicitudes de sus supervisores, dos sucursales a cargo |
| Supervisor | `supervisor@wowtime.mx` | Elena Bautista, Supervisora de Producción | 3 solicitudes, equipo e incidencias |
| Colaborador | `colaborador@wowtime.mx` | Sofía Maldonado, Operadora | App móvil: checar, vacaciones, invitados |
| Recepción | `recepcion@wowtime.mx` | Renata Cisneros, Recepcionista | Visitantes y control de acceso |

## Departamentos

| Departamento | Personas | Responsable |
| --- | --- | --- |
| Dirección General | 2 | Regina Villaseñor |
| Recursos Humanos | 4 | Marcela Quintanilla |
| Finanzas y Contabilidad | 5 | Gustavo Barrientos |
| Ventas | 7 (4 en Monterrey y 3 en Guadalajara) | Rodrigo Santillán |
| Marketing | 3 | Daniela Urrutia |
| Compras | 3 | Héctor Arredondo |
| Operaciones | 10 | Arturo Cavazos |
| Logística y Almacén (Saltillo) | 6 | Sergio Dávila |
| Tecnología | 4 | Andrés Lozano |
| Calidad | 3 | Silvia Montaño |
| Atención a Clientes | 3 | Patricia Ledezma |

## Casos incluidos

- **Esquemas:** presencial, híbrido, home office, solo terminal, solo app, con foto obligatoria (choferes) y sin registro de asistencia (Dirección).
- **Turnos:** oficina, producción matutino, producción vespertino y almacén.
- **Asistencia:** 45 días con puntuales, retardos, faltas, salidas omitidas y registros fuera de área.
- **Solicitudes:** pendientes en cada nivel, aprobadas, rechazadas, personas de vacaciones hoy y permiso por horas.
- **Otros:** incapacidad vigente, comisión, apoyo en otra sucursal, delegación de aprobaciones, visitas, documentos vencidos y por vencer, cumpleaños próximos y dos ingresos recientes con expediente incompleto.

**Checar es con el rostro**, en celular y computadora. Nadie tiene rostro registrado: la primera vez se registra en vivo desde la pantalla de checar, con el aviso de privacidad, y de inmediato se puede checar. RH lo aprueba después desde la ficha.

## Datos al día

Con `Demo__Activa=true` en `backend/WowTime.Api/.env`, cada 10 minutos se completan las checadas y visitas ficticias que falten. Así la demo no envejece aunque pasen los días. Solo actúa sobre esta empresa.

`colaborador@` y `supervisor@` quedan sin checar hasta las 22:00, para registrar su entrada en vivo. Las solicitudes no se renuevan solas: para eso se recarga la demo.

## Antes de presentar

- **Checar con el teléfono requiere HTTPS.** En `http://localhost:5173` la ubicación y la cámara funcionan; en `http://<IP>:5173` el navegador las bloquea.
- **Geocerca:** si quien presenta no está cerca del Corporativo Monterrey (Av. Constitución 400), el sistema pedirá una justificación por estar fuera del área. Se puede cambiar la ubicación de la sucursal en Configuración.

## Volver a los datos reales

En `backend/WowTime.Api/.env`:

```
ConnectionStrings__Default=...Database=wowtime_inova...
Integracion__InovaOS__Activa=true
Integracion__InovaOS__MigrarCadaHora=true
Demo__Activa=false
```

Después, publicar el cambio en IIS con `backend\publicar-iis.ps1 -CopiarEnv -Puerto 5080`. **Ojo:** esa API es la que atiende la dirección pública; no lo hagas mientras el sitio de Vercel apunte a este servidor, o los datos reales quedarían accesibles desde internet.
