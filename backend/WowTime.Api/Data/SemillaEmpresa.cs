using Microsoft.EntityFrameworkCore;
using WowTime.Api.Domain;
using WowTime.Api.Infra;
using WowTime.Api.Services;

namespace WowTime.Api.Data;

/// <summary>
/// Empresa ficticia para demostraciones: 50 colaboradores en 11 departamentos y 3 sucursales, con todos los roles.
/// Se carga con el comando "demo --reiniciar". Las personas, correos y documentos son inventados.
/// Con Demo__Activa=true, <see cref="Completar"/> mantiene al día las checadas y visitas para que la demo no envejezca.
/// </summary>
public class SemillaEmpresa(AppDb db, IReloj reloj, Almacen almacen, Semilla semilla, ServicioSaldos saldos, ServicioAsistencia asistencia, Notificador notif, IConfiguration cfg, ILogger<SemillaEmpresa> log)
{
    private const string Tz = "America/Monterrey";
    private const string Mty = "Corporativo Monterrey", Slt = "Centro Logístico Saltillo", Gdl = "Oficina Guadalajara";
    /// <summary>Cuentas para checar en vivo: el sistema no registra por ellas la jornada de hoy hasta las 22:00.</summary>
    private static readonly string[] ChecanEnVivo = ["colaborador@wowtime.mx", "supervisor@wowtime.mx"];
    private const string PrefijoVisita = "DEMO";

    private readonly Random rnd = new(50);

    /// <summary>Demo__Password si está definida (obligatoria si la demo se ve desde Internet); si no, la contraseña pública del repositorio.</summary>
    private string Contrasena => cfg["Demo:Password"] is { Length: > 0 } p ? p : Semilla.PasswordDemo;

    // Anios: antigüedad en años; menos de 1 = nuevo ingreso
    private record Persona(int N, string Nombres, string Apellidos, char Genero, string Puesto, string Area, string Sucursal, string Turno, int? Jefe, double Anios,
        string[] Roles, string? Correo = null, Modalidad Modalidad = Modalidad.Presencial, MetodoRegistro Registro = MetodoRegistro.TerminalYApp);

    private static readonly string[] Col = [Roles.Colaborador], Sup = [Roles.Supervisor, Roles.Colaborador], Ger = [Roles.Gerente, Roles.Colaborador];
    private const string Oficina = "Oficina", Matutino = "Matutino", Vespertino = "Vespertino", Bodega = "Almacén";

    private static readonly Persona[] Personas =
    [
        new(1, "Regina", "Villaseñor Lara", 'F', "Directora General", "Dirección General", Mty, Oficina, null, 11.3, [Roles.Administrador, Roles.Gerente, Roles.Colaborador], "direccion", Modalidad.Hibrido, MetodoRegistro.Ninguno),
        new(2, "Paulina", "Arreola Ríos", 'F', "Asistente de Dirección", "Dirección General", Mty, Oficina, 1, 4.6, Col),

        new(3, "Marcela", "Quintanilla Sada", 'F', "Gerente de Recursos Humanos", "Recursos Humanos", Mty, Oficina, 1, 8.2, [Roles.RecursosHumanos, Roles.Gerente, Roles.Colaborador], "rh", Modalidad.Hibrido),
        new(4, "Iván", "Bustamante Rocha", 'M', "Generalista de Recursos Humanos", "Recursos Humanos", Mty, Oficina, 3, 3.4, [Roles.RecursosHumanos, Roles.Colaborador]),
        new(5, "Ximena", "Olvera Pineda", 'F', "Especialista en Reclutamiento", "Recursos Humanos", Mty, Oficina, 3, 1.7, Col, null, Modalidad.Hibrido),
        new(6, "Renata", "Cisneros Báez", 'F', "Recepcionista", "Recursos Humanos", Mty, Oficina, 3, 2.3, [Roles.Recepcion, Roles.Colaborador], "recepcion"),

        new(7, "Gustavo", "Barrientos Leal", 'M', "Gerente de Finanzas", "Finanzas y Contabilidad", Mty, Oficina, 1, 9.1, Ger, null, Modalidad.Hibrido),
        new(8, "Lorena", "Zepeda Mares", 'F', "Contadora General", "Finanzas y Contabilidad", Mty, Oficina, 7, 6.5, Sup),
        new(9, "Adrián", "Montemayor Cano", 'M', "Analista de Cuentas por Pagar", "Finanzas y Contabilidad", Mty, Oficina, 8, 2.8, Col),
        new(10, "Itzel", "Carranza Vela", 'F', "Analista de Cuentas por Cobrar", "Finanzas y Contabilidad", Mty, Oficina, 8, 3.7, Col),
        new(11, "Nadia", "Escobedo Luján", 'F', "Especialista en Nóminas", "Finanzas y Contabilidad", Mty, Oficina, 8, 5.2, Col),

        new(12, "Rodrigo", "Santillán Peña", 'M', "Gerente Comercial", "Ventas", Mty, Oficina, 1, 7.6, Ger, null, Modalidad.Hibrido),
        new(13, "Fabiola", "Arizpe Cantú", 'F', "Supervisora de Ventas", "Ventas", Mty, Oficina, 12, 5.8, Sup),
        new(14, "Mauricio", "Tijerina Lozoya", 'M', "Ejecutivo de Ventas", "Ventas", Mty, Oficina, 13, 2.2, Col, null, Modalidad.Presencial, MetodoRegistro.App),
        new(15, "Jimena", "Ochoa Farías", 'F', "Ejecutiva de Ventas", "Ventas", Mty, Oficina, 13, 1.4, Col, null, Modalidad.Presencial, MetodoRegistro.App),
        new(16, "Óscar", "Valdivia Murillo", 'M', "Coordinador Regional de Ventas", "Ventas", Gdl, Oficina, 12, 4.3, Sup),
        new(17, "Esteban", "Luna Casillas", 'M', "Ejecutivo de Ventas", "Ventas", Gdl, Oficina, 16, 2.6, Col, null, Modalidad.Presencial, MetodoRegistro.App),
        new(18, "Berenice", "Padilla Orozco", 'F', "Ejecutiva de Ventas", "Ventas", Gdl, Oficina, 16, 1.2, Col, null, Modalidad.Presencial, MetodoRegistro.App),

        new(19, "Daniela", "Urrutia Garay", 'F', "Coordinadora de Marketing", "Marketing", Mty, Oficina, 12, 3.9, Sup, null, Modalidad.Hibrido),
        new(20, "Bruno", "Sepúlveda Marín", 'M', "Diseñador Gráfico", "Marketing", Mty, Oficina, 19, 2.4, Col, null, Modalidad.HomeOffice, MetodoRegistro.App),
        new(21, "Camila", "Rangel Duarte", 'F', "Community Manager", "Marketing", Mty, Oficina, 19, 0.05, Col, null, Modalidad.Hibrido),

        new(22, "Héctor", "Arredondo Siller", 'M', "Jefe de Compras", "Compras", Mty, Oficina, 7, 6.9, Sup),
        new(23, "Alicia", "Monsiváis Tamez", 'F', "Compradora", "Compras", Mty, Oficina, 22, 3.3, Col),
        new(24, "Samuel", "Ibarra Nieto", 'M', "Auxiliar de Compras", "Compras", Mty, Oficina, 22, 0.35, Col),

        new(25, "Arturo", "Cavazos Benavides", 'M', "Gerente de Operaciones", "Operaciones", Mty, Oficina, 1, 10.4, Ger, "gerente"),
        new(26, "Elena", "Bautista Corona", 'F', "Supervisora de Producción", "Operaciones", Mty, Matutino, 25, 5.4, Sup, "supervisor"),
        new(27, "Sofía", "Maldonado Rivas", 'F', "Operadora de Producción", "Operaciones", Mty, Matutino, 26, 3.2, Col, "colaborador"),
        new(28, "Julián", "Ponce Arévalo", 'M', "Operador de Producción", "Operaciones", Mty, Matutino, 26, 2.1, Col),
        new(29, "Mireya", "Tovar Saucedo", 'F', "Operadora de Producción", "Operaciones", Mty, Matutino, 26, 4.7, Col),
        new(30, "Fidel", "Arroyo Zúñiga", 'M', "Técnico de Mantenimiento", "Operaciones", Mty, Matutino, 26, 6.1, Col, null, Modalidad.Presencial, MetodoRegistro.Terminal),
        new(31, "Raúl", "Esquivel Manzo", 'M', "Supervisor de Producción", "Operaciones", Mty, Vespertino, 25, 7.2, Sup),
        new(32, "Noemí", "Cordero Alanís", 'F', "Operadora de Producción", "Operaciones", Mty, Vespertino, 31, 1.9, Col, null, Modalidad.Presencial, MetodoRegistro.Terminal),
        new(33, "Víctor", "Galindo Requena", 'M', "Operador de Producción", "Operaciones", Mty, Vespertino, 31, 3.6, Col, null, Modalidad.Presencial, MetodoRegistro.Terminal),
        new(34, "Tania", "Robledo Espino", 'F', "Operadora de Producción", "Operaciones", Mty, Vespertino, 31, 2.7, Col),

        new(35, "Sergio", "Dávila Montoya", 'M', "Jefe de Logística", "Logística y Almacén", Slt, Bodega, 25, 6.3, Sup),
        new(36, "Leticia", "Sandoval Prado", 'F', "Encargada de Almacén", "Logística y Almacén", Slt, Bodega, 35, 4.1, Col),
        new(37, "Ulises", "Pineda Barrera", 'M', "Montacarguista", "Logística y Almacén", Slt, Bodega, 35, 2.9, Col, null, Modalidad.Presencial, MetodoRegistro.Terminal),
        new(38, "Graciela", "Nava Cepeda", 'F', "Almacenista", "Logística y Almacén", Slt, Bodega, 35, 3.8, Col, null, Modalidad.Presencial, MetodoRegistro.Terminal),
        new(39, "Tomás", "Huerta Ledesma", 'M', "Chofer Repartidor", "Logística y Almacén", Slt, Bodega, 35, 5.6, Col, null, Modalidad.Presencial, MetodoRegistro.App),
        new(40, "Abel", "Cárdenas Fierro", 'M', "Chofer Repartidor", "Logística y Almacén", Slt, Bodega, 35, 1.6, Col, null, Modalidad.Presencial, MetodoRegistro.App),

        new(41, "Andrés", "Lozano Treviño", 'M', "Gerente de Tecnología", "Tecnología", Mty, Oficina, 1, 7.9, [Roles.Administrador, Roles.Gerente, Roles.Colaborador], "admin", Modalidad.Hibrido),
        new(42, "Karina", "Mejía Alvarado", 'F', "Desarrolladora de Software", "Tecnología", Mty, Oficina, 41, 3.1, Col, null, Modalidad.HomeOffice, MetodoRegistro.App),
        new(43, "Pablo", "Rentería Solís", 'M', "Soporte Técnico", "Tecnología", Mty, Oficina, 41, 2.5, Col),
        new(44, "Erick", "Zamora Benítez", 'M', "Desarrollador de Software", "Tecnología", Mty, Oficina, 41, 1.8, Col, null, Modalidad.Hibrido),

        new(45, "Silvia", "Montaño Garibay", 'F', "Jefa de Calidad", "Calidad", Mty, Matutino, 25, 8.7, Sup),
        new(46, "Ángel", "Cortés Villegas", 'M', "Inspector de Calidad", "Calidad", Mty, Matutino, 45, 2.3, Col),
        new(47, "Rebeca", "Solano Peralta", 'F', "Inspectora de Calidad", "Calidad", Mty, Matutino, 45, 4.4, Col),

        new(48, "Patricia", "Ledezma Avilés", 'F', "Coordinadora de Atención a Clientes", "Atención a Clientes", Mty, Oficina, 12, 5.1, Sup),
        new(49, "Omar", "Villegas Tejeda", 'M', "Agente de Atención a Clientes", "Atención a Clientes", Mty, Oficina, 48, 2.0, Col),
        new(50, "Yesenia", "Franco Bernal", 'F', "Agente de Atención a Clientes", "Atención a Clientes", Mty, Oficina, 48, 1.3, Col),
    ];

    // ─────────────────────────── Carga ───────────────────────────

    public async Task Cargar(bool reiniciar)
    {
        if (await db.Colaboradores.AnyAsync())
        {
            if (!reiniciar) throw new InvalidOperationException("La base ya tiene colaboradores. Usa 'demo --reiniciar' para borrar todo y volver a cargar.");
            await semilla.Vaciar();
        }
        await semilla.Catalogos();
        db.Usuarios.RemoveRange(db.Usuarios);
        await db.SaveChangesAsync();

        var hoy = Zona.Hoy(reloj, Tz);
        var empresa = await db.Empresas.FirstAsync();
        empresa.Nombre = "Grupo Altamira (Demo)"; empresa.PrefijoNumero = "GA-";
        (await db.Parametros.FirstAsync(p => p.Clave == Parametros.PrefijoNumero)).Valor = "GA-";
        await Lemas();

        // Organización
        var suc = new Dictionary<string, Sucursal>
        {
            [Mty] = new() { EmpresaId = empresa.Id, Nombre = Mty, Direccion = "Av. Constitución 400 Ote., Centro, Monterrey, N.L.", Latitud = 25.6694, Longitud = -100.3097, RadioMetros = 200, ZonaHoraria = Tz },
            [Slt] = new() { EmpresaId = empresa.Id, Nombre = Slt, Direccion = "Blvd. Venustiano Carranza 2300, Centro, Saltillo, Coah.", Latitud = 25.4383, Longitud = -100.9737, RadioMetros = 250, ZonaHoraria = Tz },
            [Gdl] = new() { EmpresaId = empresa.Id, Nombre = Gdl, Direccion = "Av. Vallarta 1500, Col. Americana, Guadalajara, Jal.", Latitud = 20.6741, Longitud = -103.3687, RadioMetros = 150, ZonaHoraria = "America/Mexico_City" },
        };
        foreach (var s in suc.Values) { db.Sucursales.Add(s); await db.SaveChangesAsync(); }
        var areas = Personas.Select(p => (p.Sucursal, p.Area)).Distinct().ToDictionary(k => k, k => new Area { SucursalId = suc[k.Sucursal].Id, Nombre = k.Area });
        db.Areas.AddRange(areas.Values);
        await db.SaveChangesAsync();
        var equipos = Personas.Where(p => p.N != 1).Select(p => (p.Sucursal, p.Area, Equipo: NombreEquipo(p))).Distinct()
            .ToDictionary(k => k, k => new Equipo { AreaId = areas[(k.Sucursal, k.Area)].Id, Nombre = k.Equipo, CoberturaMinima = k.Area is "Operaciones" or "Logística y Almacén" ? 75 : 60 });
        db.Equipos.AddRange(equipos.Values);
        var puestos = Personas.GroupBy(p => p.Puesto).ToDictionary(g => g.Key, g => new Puesto { Nombre = g.Key, Nivel = Nivel(g.First()) });
        db.Puestos.AddRange(puestos.Values);
        var turnos = new Dictionary<string, Turno>
        {
            [Oficina] = new() { Nombre = "Oficina", HoraEntrada = new(9, 0), HoraSalida = new(18, 0), ToleranciaMinutos = 10, DiasDescanso = [6, 7] },
            [Matutino] = new() { Nombre = "Producción matutino", HoraEntrada = new(7, 0), HoraSalida = new(15, 0), ToleranciaMinutos = 5, DiasDescanso = [7] },
            [Vespertino] = new() { Nombre = "Producción vespertino", HoraEntrada = new(14, 0), HoraSalida = new(22, 0), ToleranciaMinutos = 5, DiasDescanso = [7] },
            [Bodega] = new() { Nombre = "Almacén", HoraEntrada = new(8, 0), HoraSalida = new(17, 0), ToleranciaMinutos = 10, DiasDescanso = [6, 7] },
        };
        db.Turnos.AddRange(turnos.Values);
        var terminal = suc.ToDictionary(s => s.Key, s => new Dispositivo { Nombre = $"Lector de acceso {s.Key.Split(' ')[^1]}", Tipo = TipoDispositivo.Terminal, SucursalId = s.Value.Id });
        db.Dispositivos.AddRange(terminal.Values);
        db.Dispositivos.AddRange(
            new Dispositivo { Nombre = "Lector QR de Recepción", Tipo = TipoDispositivo.LectorQr, SucursalId = suc[Mty].Id },
            new Dispositivo { Nombre = "Quiosco de asistencia", Tipo = TipoDispositivo.Kiosco, SucursalId = suc[Mty].Id });
        await db.SaveChangesAsync();
        var tiposDoc = await db.TiposDocumento.OrderBy(t => t.Id).ToListAsync();
        foreach (var p in puestos.Values) foreach (var t in tiposDoc) db.PuestoDocumentos.Add(new PuestoDocumento { PuestoId = p.Id, TipoDocumentoId = t.Id });

        // Colaboradores y usuarios: las 50 personas pueden iniciar sesión
        var pin = Hash.Password("1234"); var pwd = Hash.Password(Contrasena);
        var col = new Dictionary<int, Colaborador>();
        foreach (var p in Personas)
        {
            var s = suc[p.Sucursal]; var ingreso = hoy.AddDays(-(int)(p.Anios * 365.25));
            var nac = new DateOnly(hoy.Year - rnd.Next(24, 55), rnd.Next(1, 13), rnd.Next(1, 28));
            // Tres cumpleaños en los próximos días, para las tarjetas del resumen
            if (p.N is 11 or 28 or 49) nac = hoy.AddDays(p.N == 11 ? 1 : p.N == 28 ? 3 : 5).AddYears(-31);
            int[] remotos = p.Modalidad == Modalidad.Hibrido ? [3, 5] : p.Modalidad == Modalidad.HomeOffice ? [1, 2, 3, 4, 5] : [];
            var correo = p.Correo ?? $"{Simple(p.Nombres)}.{Simple(p.Apellidos.Split(' ')[0])}";
            col[p.N] = new Colaborador
            {
                Numero = $"GA-{p.N:D4}", Nombres = p.Nombres, Apellidos = p.Apellidos, Genero = p.Genero == 'F' ? "Femenino" : "Masculino", Email = $"{correo}@wowtime.mx",
                PuestoId = puestos[p.Puesto].Id, AreaId = areas[(p.Sucursal, p.Area)].Id, SucursalId = s.Id, TurnoId = turnos[p.Turno].Id,
                EquipoId = p.N == 1 ? null : equipos[(p.Sucursal, p.Area, NombreEquipo(p))].Id, FechaIngreso = ingreso, FechaNacimiento = nac,
                Telefono = $"8100{rnd.Next(100000, 999999)}", DispositivoId = terminal[p.Sucursal].Id, PinHash = pin,
                Curp = $"{Clave(p)}{nac:yyMMdd}{(p.Genero == 'F' ? 'M' : 'H')}NLXXX0{rnd.Next(1, 9)}", Rfc = $"{Clave(p)}{nac:yyMMdd}XX{rnd.Next(1, 9)}", Nss = $"{rnd.Next(10000, 99999)}{rnd.Next(100000, 999999)}",
                Direccion = $"Calle Ejemplo {rnd.Next(100, 2500)}, {s.Direccion!.Split(", ", 2)[1]}",
                ContactoEmergenciaNombre = $"{(p.Genero == 'F' ? "Manuel" : "Teresa")} {p.Apellidos.Split(' ')[^1]}", ContactoEmergenciaTelefono = $"8100{rnd.Next(100000, 999999)}",
                Esquema = new EsquemaTrabajo
                {
                    Modalidad = p.Modalidad, CentroBaseSucursalId = s.Id, DiasRemotos = remotos, RegistroPermitido = p.Registro,
                    DiasOficina = Enumerable.Range(1, 7).Where(d => !turnos[p.Turno].DiasDescanso.Contains(d) && !remotos.Contains(d)).ToArray()
                }
            };
            db.Colaboradores.Add(col[p.N]);
            await db.SaveChangesAsync(); // uno por uno: el Id sigue el orden de la lista
        }
        foreach (var p in Personas) col[p.N].SupervisorId = p.Jefe is int j ? col[j].Id : null;
        foreach (var p in Personas.Where(p => p.Modalidad != Modalidad.Presencial))
            db.UbicacionesAutorizadas.Add(new UbicacionAutorizada { ColaboradorId = col[p.N].Id, Tipo = TipoUbicacion.Domicilio, Nombre = "Domicilio", Latitud = 25.65 + rnd.NextDouble() * 0.05, Longitud = -100.36 + rnd.NextDouble() * 0.08, RadioMetros = 150 });
        var todas = suc.Values.Select(s => s.Id).ToArray();
        var us = Personas.ToDictionary(p => p.N, p => new Usuario
        {
            ColaboradorId = col[p.N].Id, Email = col[p.N].Email!, Nombre = $"{p.Nombres} {p.Apellidos.Split(' ')[0]}", PasswordHash = pwd, Roles = p.Roles,
            Sucursales = p.Roles.Contains(Roles.Administrador) ? [] : p.Roles.Contains(Roles.RecursosHumanos) || p.Roles.Contains(Roles.Gerente) ? todas : [suc[p.Sucursal].Id]
        });
        db.Usuarios.AddRange(us.Values);
        await db.SaveChangesAsync();

        // Saldos de vacaciones
        var pol = await db.Politicas.Include(p => p.Tabla).FirstAsync(p => p.PorDefecto);
        foreach (var c in col.Values) await saldos.Otorgar(c, pol, hoy);
        await db.SaveChangesAsync();
        foreach (var s in await db.Saldos.ToListAsync())
        {
            s.DiasUsados = s.FechaLimite <= hoy.AddDays(60) ? s.DiasOtorgados - rnd.Next(6, 9) : rnd.Next(0, 8);
            if (s.DiasUsados > 0) db.MovimientosSaldo.Add(new MovimientoSaldo { SaldoVacacionesId = s.Id, ColaboradorId = s.ColaboradorId, Tipo = TipoMovimientoSaldo.Consumo, Dias = s.DiasUsados, Fecha = reloj.Ahora, Motivo = "Vacaciones tomadas antes del arranque del sistema" });
        }
        await db.SaveChangesAsync();

        // Las ausencias van antes que la asistencia: así nadie checa estando de vacaciones
        await Solicitudes(col, us, hoy);
        await Ausencias(col, us, suc, hoy);
        await Completar(hoy.AddDays(-45));
        await ResolverIncidencias(us, hoy);
        // Los choferes checan con foto de evidencia (de aquí en adelante: el historial ficticio no lleva fotos)
        foreach (var n in new[] { 39, 40 }) col[n].Esquema!.RequiereFoto = true;
        await Documentos(col, tiposDoc, hoy);
        await Fichas(col, us, hoy);
        log.LogInformation("Empresa de demostración cargada: {N} colaboradores.", col.Count);
    }

    /// <summary>Aplica Demo__Password a todas las cuentas y cierra las sesiones abiertas, sin recargar los datos.</summary>
    public async Task<int> CambiarContrasena()
    {
        var hash = Hash.Password(Contrasena);
        await db.TokensRenovacion.ExecuteDeleteAsync();
        return await db.Usuarios.ExecuteUpdateAsync(u => u.SetProperty(x => x.PasswordHash, hash));
    }

    private static string NombreEquipo(Persona p) => p.Area switch
    {
        "Operaciones" => p.N == 25 ? "Gerencia de Operaciones" : p.Turno == Vespertino ? "Producción vespertino" : "Producción matutino",
        "Ventas" => p.Sucursal == Gdl ? "Ventas Occidente" : "Ventas Norte",
        _ => $"Equipo {p.Area}"
    };
    private static int Nivel(Persona p) => p.N == 1 ? 1 : p.Roles.Contains(Roles.Gerente) ? 2 : p.Roles.Contains(Roles.Supervisor) ? 3 : 4;
    private static string Simple(string s) => s.Normalizar().Replace(" ", "").Replace("ñ", "n");
    private static string Clave(Persona p) => (Simple(p.Apellidos)[..2] + Simple(p.Apellidos.Split(' ')[^1])[..1] + Simple(p.Nombres)[..1]).ToUpperInvariant();

    private async Task Lemas()
    {
        var textos = new Dictionary<string, string>
        {
            ["logo_lema"] = "Personas que mueven la empresa", ["menu_pie"] = "Un gran equipo hace grandes resultados",
            ["dashboard_banner"] = "Equipos en orden, personas más felices.", ["movil_inicio_lema"] = "Un buen equipo hace grandes días",
        };
        foreach (var m in await db.MensajesMarca.ToListAsync()) if (textos.TryGetValue(m.Ubicacion, out var t)) m.Texto = t;
        await db.SaveChangesAsync();
    }

    // ─────────────────────────── Solicitudes y ausencias ───────────────────────────

    private async Task Solicitudes(Dictionary<int, Colaborador> col, Dictionary<int, Usuario> us, DateOnly hoy)
    {
        var reglas = await db.Reglas.ToListAsync();
        var permisos = await db.TiposPermiso.ToDictionaryAsync(t => t.Nombre);
        var turnos = await db.Turnos.ToDictionaryAsync(t => t.Id);
        var festivos = await db.DiasFestivos.Select(f => f.Fecha).ToListAsync();
        var folio = 1;

        // paso: 1 = espera al jefe, 2 = espera a RH. Permiso nulo = vacaciones.
        async Task S(int n, DateOnly ini, DateOnly fin, EstadoSolicitud estado, int paso = 2, string? permiso = null, int? cubre = null, string? comentario = null, string? rechazo = null)
        {
            var c = col[n]; var jefe = Personas[n - 1].Jefe!.Value;
            var conReportes = Personas.Any(p => p.Jefe == n);
            var descanso = turnos[c.TurnoId!.Value].DiasDescanso;
            while (festivos.Contains(ini) || descanso.Contains(Reglas.DiaIso(ini))) { ini = ini.AddDays(1); if (fin < ini) fin = ini; }
            var tp = permiso is null ? null : permisos[permiso];
            var regla = reglas.First(r => r.Clave == (conReportes ? "solicitud_supervisor" : tp is null ? "vacaciones" : "permisos"));
            // Nadie de RH decide su propia solicitud ni los dos pasos de la misma
            var rh = n == 3 || (jefe == 3 && n != 4) ? us[4] : us[3];
            var creada = estado == EstadoSolicitud.Pendiente
                ? reloj.Ahora.AddDays(-rnd.Next(1, 4)).AddMinutes(-rnd.Next(0, 300))
                : Zona.AUtc(Menor(ini.AddDays(-rnd.Next(8, 20)), hoy.AddDays(-6)).ToDateTime(new TimeOnly(rnd.Next(9, 17), rnd.Next(60))), Tz);
            var s = new Solicitud
            {
                Folio = $"{(tp is null ? "VAC" : "PER")}-{folio++:D5}", Tipo = tp is null ? TipoSolicitud.Vacaciones : TipoSolicitud.Permiso, TipoPermisoId = tp?.Id, Descuento = tp?.DiasDescuento,
                ColaboradorId = c.Id, SucursalId = c.SucursalId, FechaInicio = ini, FechaFin = fin, DiasHabiles = Reglas.DiasHabiles(ini, fin, descanso, festivos),
                CoberturaColaboradorId = cubre is int k ? col[k].Id : null, Comentario = comentario, Estado = estado, PasoActual = paso, ReglaAprobacionId = regla.Id, ReglaNombre = regla.Nombre,
                CapturadaPorUsuarioId = us[n].Id, MotivoRechazo = rechazo, CreadoEn = creada
            };
            var p1 = new PasoAprobacion { Orden = 1, TipoAprobador = conReportes ? TipoAprobador.Gerente : TipoAprobador.SupervisorDirecto, TitularColaboradorId = col[jefe].Id, Estado = EstadoPaso.Pendiente };
            var p2 = new PasoAprobacion { Orden = 2, TipoAprobador = TipoAprobador.RecursosHumanos };
            if (paso == 2) { p1.Estado = EstadoPaso.Aprobado; p1.DecididoPorUsuarioId = us[jefe].Id; p1.DecididoPorNombre = us[jefe].Nombre; p1.Fecha = creada.AddHours(5); p2.Estado = EstadoPaso.Pendiente; }
            if (estado is EstadoSolicitud.Aprobada or EstadoSolicitud.Rechazada)
            {
                p2.Estado = estado == EstadoSolicitud.Aprobada ? EstadoPaso.Aprobado : EstadoPaso.Rechazado;
                p2.DecididoPorUsuarioId = rh.Id; p2.DecididoPorNombre = rh.Nombre; p2.Motivo = rechazo; p2.Fecha = s.ResueltaEn = creada.AddDays(1);
            }
            s.Pasos = [p1, p2];
            db.Solicitudes.Add(s);
            await db.SaveChangesAsync();
            var dias = s.DiasADescontar;
            if (dias > 0 && estado is EstadoSolicitud.Pendiente or EstadoSolicitud.Aprobada && dias > 0)
            {
                var saldo = await ServicioSaldos.Vigentes(db.Saldos.Where(x => x.ColaboradorId == c.Id), hoy).OrderBy(x => x.FechaLimite).FirstAsync();
                if (saldo.Disponibles < dias) saldo.DiasUsados = Math.Max(0, saldo.DiasUsados - (dias - saldo.Disponibles));
                void Mov(TipoMovimientoSaldo t, DateTime f) => db.MovimientosSaldo.Add(new MovimientoSaldo { SaldoVacacionesId = saldo.Id, ColaboradorId = c.Id, Tipo = t, Dias = dias, SolicitudId = s.Id, Fecha = f, Motivo = $"Solicitud {s.Folio}" });
                Mov(TipoMovimientoSaldo.Compromiso, creada);
                if (estado == EstadoSolicitud.Aprobada) { saldo.DiasUsados += dias; Mov(TipoMovimientoSaldo.Consumo, s.ResueltaEn!.Value); } else saldo.DiasComprometidos += dias;
            }
            if (estado == EstadoSolicitud.Pendiente)
            {
                var titulo = $"Solicitud por aprobar: {c.Nombres} {c.Apellidos.Split(' ')[0]}"; var que = tp?.Nombre ?? "Vacaciones";
                if (paso == 1) await notif.Enviar(us[jefe].Id, "solicitud_por_aprobar", titulo, que, "/aprobaciones", $"demo:{s.Folio}");
                else await notif.EnviarARol(Roles.RecursosHumanos, c.SucursalId, "solicitud_por_aprobar", titulo, que, "/aprobaciones", $"demo:{s.Folio}", [us[n].Id, us[jefe].Id]);
            }
            await db.SaveChangesAsync();
        }

        var lun = hoy.AddDays(1); while (lun.DayOfWeek != DayOfWeek.Monday) lun = lun.AddDays(1);
        DateOnly L(int semanas, int dia = 0) => lun.AddDays(7 * semanas + dia);
        const EstadoSolicitud Pen = EstadoSolicitud.Pendiente, Apr = EstadoSolicitud.Aprobada, Rec = EstadoSolicitud.Rechazada;

        // Bandeja de la supervisora (supervisor@)
        await S(27, L(2), L(2, 4), Pen, 1, null, 29, "Viaje familiar");
        await S(28, L(0, 3), L(0, 3), Pen, 1, "Permiso personal", null, "Trámite en el banco");
        await S(29, L(1, 1), L(1, 1), Pen, 1, "Cita médica", null, "Consulta de seguimiento");
        // Bandeja del gerente (gerente@)
        await S(26, L(3), L(3, 4), Pen, 1, null, 31, "Vacaciones con mi familia");
        await S(35, L(1), L(1, 2), Pen, 1, null, 36);
        await S(31, L(0, 2), L(0, 2), Pen, 1, "Permiso personal", null, "Trámite escolar");
        // Bandejas de otros jefes
        await S(12, L(4), L(4, 4), Pen, 1, null, 13);
        await S(44, L(2, 3), L(2, 4), Pen, 1, null, 42);
        // Bandeja de Recursos Humanos (rh@)
        await S(14, L(1), L(1, 4), Pen, 2, null, 15, "Boda de mi hermana");
        await S(10, L(2), L(2, 2), Pen, 2, null, 9);
        await S(37, L(3), L(3, 4), Pen, 2, null, 38);
        await S(33, L(0, 4), L(0, 4), Pen, 2, "Permiso sin goce de sueldo", null, "Asunto personal");
        await S(50, L(2), L(2, 4), Pen, 2, null, 49, "Viaje a la playa");
        await S(5, L(1, 3), L(1, 4), Pen, 2, null, 4); // la decide Iván: Marcela ya aprobó como jefa
        // De vacaciones hoy
        await S(9, hoy.AddDays(-2), hoy.AddDays(3), Apr, cubre: 10);
        await S(38, hoy.AddDays(-1), hoy.AddDays(4), Apr, cubre: 36);
        await S(20, hoy.AddDays(-3), hoy.AddDays(1), Apr, cubre: 21);
        // Próximas ya aprobadas
        await S(11, L(1), L(1, 4), Apr, cubre: 8);
        await S(49, L(3), L(3, 2), Apr, cubre: 50);
        await S(47, L(1), L(1, 3), Apr, cubre: 46);
        await S(23, L(2), L(2, 4), Apr, cubre: 22);
        await S(2, L(4), L(4, 4), Apr);
        await S(46, hoy.AddDays(1), hoy.AddDays(1), Apr, permiso: "Permiso de 3 horas", comentario: "Cita con el dentista");
        // Historial
        (int n, int dias, int largo)[] pasadas = [(3, 38, 4), (7, 24, 2), (8, 31, 4), (13, 17, 4), (15, 20, 1), (17, 40, 4), (19, 12, 2), (22, 34, 3), (27, 41, 1), (30, 27, 4), (34, 19, 3), (36, 36, 4), (39, 13, 3), (42, 22, 4), (45, 43, 3), (48, 28, 2)];
        foreach (var (n, d, largo) in pasadas) await S(n, hoy.AddDays(-d), hoy.AddDays(-d + largo), Apr);
        await S(16, hoy.AddDays(-15), hoy.AddDays(-15), Apr, permiso: "Permiso personal", comentario: "Mudanza");
        await S(32, hoy.AddDays(-26), hoy.AddDays(-26), Apr, permiso: "Cita médica");
        await S(43, hoy.AddDays(-33), hoy.AddDays(-29), Apr, permiso: "Permiso por paternidad");
        await S(24, hoy.AddDays(-10), hoy.AddDays(-10), Rec, permiso: "Permiso personal", rechazo: "Coincide con el inventario de cierre de mes.");
        await S(18, hoy.AddDays(-9), hoy.AddDays(-7), Rec, rechazo: "Ya hay dos personas de Ventas ausentes en esas fechas.");
    }

    private static DateOnly Menor(DateOnly a, DateOnly b) => a < b ? a : b;

    private async Task Ausencias(Dictionary<int, Colaborador> col, Dictionary<int, Usuario> us, Dictionary<string, Sucursal> suc, DateOnly hoy)
    {
        db.Incapacidades.AddRange(
            new Incapacidad { ColaboradorId = col[30].Id, FechaInicio = hoy.AddDays(-2), FechaFin = hoy.AddDays(5), Folio = "DEMO-IMSS-001", Tipo = "Enfermedad general", Nota = "Reposo por indicación médica" },
            new Incapacidad { ColaboradorId = col[40].Id, FechaInicio = hoy.AddDays(-25), FechaFin = hoy.AddDays(-19), Folio = "DEMO-IMSS-002", Tipo = "Riesgo de trabajo", Nota = "Esguince de tobillo" });
        db.Asignaciones.AddRange(
            new AsignacionTemporal { ColaboradorId = col[43].Id, Tipo = TipoAsignacion.OtraSucursal, SucursalId = suc[Slt].Id, FechaInicio = hoy.AddDays(-1), FechaFin = hoy.AddDays(3), Motivo = "Instalación de red en Saltillo", Estado = "Vigente" },
            new AsignacionTemporal { ColaboradorId = col[15].Id, Tipo = TipoAsignacion.Comision, FechaInicio = hoy, FechaFin = hoy.AddDays(1), Motivo = "Visita a clientes en Apodaca", Estado = "Vigente" },
            new AsignacionTemporal { ColaboradorId = col[8].Id, Tipo = TipoAsignacion.HomeOffice, FechaInicio = hoy.AddDays(7), FechaFin = hoy.AddDays(11), Motivo = "Cierre contable anual", Estado = "Programada" });
        db.Delegaciones.Add(new Delegacion { DeColaboradorId = col[12].Id, HaciaColaboradorId = col[13].Id, FechaInicio = hoy.AddDays(-1), FechaFin = hoy.AddDays(6), Tipos = [TipoSolicitud.Vacaciones, TipoSolicitud.Permiso], CreadoPor = us[12].Id });
        await db.SaveChangesAsync();
    }

    // ─────────────────────────── Asistencia y visitas (se mantienen al día) ───────────────────────────

    /// <summary>
    /// Genera las checadas y visitas ficticias que falten hasta este momento, con las mismas reglas de jornada del sistema,
    /// y cierra los días pasados. Idempotente: respeta lo que alguien registre en vivo. Solo actúa sobre la empresa de demostración.
    /// </summary>
    public async Task<string> Completar(DateOnly? desde = null)
    {
        if (await db.Colaboradores.AnyAsync(c => c.OrigenId != null) || !await db.Empresas.AnyAsync(e => e.Nombre == "Grupo Altamira (Demo)" || e.PrefijoNumero == "GA-"))
            return "Omitida: la base no es la empresa de demostración";
        var ahora = Zona.ALocal(reloj.Ahora, Tz); var hoy = DateOnly.FromDateTime(ahora);
        var cerrados = (await db.EjecucionesTarea.Where(e => e.Tarea.StartsWith("cierre_dia:")).Select(e => e.Fecha).ToListAsync()).ToHashSet();
        var ini = desde ?? (cerrados.Count > 0 ? cerrados.Max() : hoy.AddDays(-7));
        // Solo la plantilla de la demo; a quien se dé de alta en vivo no se le inventan checadas
        var numeros = Personas.Select(p => $"GA-{p.N:D4}").ToList();
        var gente = await db.Colaboradores.Include(c => c.Turno).Include(c => c.Esquema).Include(c => c.Sucursal)
            .Where(c => c.Estatus == EstatusColaborador.Activo && numeros.Contains(c.Numero)).OrderBy(c => c.Id).ToListAsync();
        var regs = (await db.Registros.Where(r => r.FechaLocal >= ini).ToListAsync()).GroupBy(r => (r.ColaboradorId, r.FechaLocal)).ToDictionary(g => g.Key, g => g.ToList());
        var nuevas = 0;
        for (var d = ini; d <= hoy; d = d.AddDays(1))
        {
            if (cerrados.Contains(d)) continue;
            var esHoy = d == hoy;
            foreach (var c in gente)
            {
                if (c.FechaIngreso > d || c.Turno is null || c.Esquema is null || c.Esquema.RegistroPermitido == MetodoRegistro.Ninguno) continue;
                if (esHoy && ahora.Hour < 22 && ChecanEnVivo.Contains(c.Email)) continue; // de noche sí se completa, antes del cierre de las 23:00
                var mios = regs.GetValueOrDefault((c.Id, d)) ?? [];
                if (mios.Count >= 2) continue;
                // El azar depende solo de la persona y el día: repetir la tarea da el mismo resultado
                var r = new Random(c.Id * 100_003 + d.DayNumber);
                double suerte = r.NextDouble(), via = r.NextDouble(), olvida = r.NextDouble();
                int tarde = r.Next(12, 38), antes = r.Next(1, 16), despues = r.Next(0, 22), metros = r.Next(5, 90);
                if (suerte < 0.015) continue; // falta
                var j = await asistencia.JornadaDe(c, d);
                if (j.DiaDescanso || j.Festivo is not null || j.Ausencia is not null || j.HoraEntrada is not TimeOnly he || j.HoraSalida is not TimeOnly hs) continue;
                var app = j.Modalidad == Modalidad.HomeOffice || !j.PermiteTerminal || (j.PermiteApp && via < 0.2);
                var ubicado = app && j.Area?.Latitud is not null;
                RegistroAsistencia Nuevo(TipoRegistro t, DateTime local, EstadoRegistro e) => new()
                {
                    ColaboradorId = c.Id, SucursalId = c.SucursalId, Tipo = t, FechaLocal = d, HoraLocal = TimeOnly.FromDateTime(local), FechaHora = Zona.AUtc(local, Tz), Estado = e, Modalidad = j.Modalidad,
                    Origen = app ? OrigenRegistro.App : OrigenRegistro.Terminal, DispositivoId = app ? null : c.DispositivoId, LugarAutorizado = app ? j.Area?.Nombre : null,
                    Latitud = ubicado ? j.Area!.Latitud + metros / 111_195d : null, Longitud = ubicado ? j.Area!.Longitud : null, Precision = app ? 8 + metros % 15 : null,
                    DentroGeocerca = ubicado ? true : null, DistanciaMetros = ubicado ? metros : null
                };
                if (!mios.Any(x => x.Tipo == TipoRegistro.Entrada))
                {
                    var local = d.ToDateTime(he).AddMinutes(suerte > 0.94 ? tarde : -antes);
                    if (local > ahora) continue;
                    var e = Nuevo(TipoRegistro.Entrada, local, Reglas.EstadoEntrada(TimeOnly.FromDateTime(local), he, j.Tolerancia));
                    if (ubicado && suerte is > 0.9 and <= 0.94)
                    {
                        e.DentroGeocerca = false; e.DistanciaMetros = 640; e.Latitud = j.Area!.Latitud + 640 / 111_195d; e.Justificacion = "Atendí un pendiente de trabajo antes de llegar.";
                    }
                    db.Registros.Add(e); await db.SaveChangesAsync(); nuevas++;
                    if (e.Estado == EstadoRegistro.Retardo)
                        await asistencia.CrearIncidencia(c, d, TipoIncidencia.Retardo, e.Id, $"Entrada a las {e.HoraLocal:HH\\:mm}; horario {he:HH\\:mm} con {j.Tolerancia} min de tolerancia.", notificar: false);
                    if (e.DentroGeocerca == false)
                        await asistencia.CrearIncidencia(c, d, TipoIncidencia.FueraDeArea, e.Id, $"Entrada a 640 m del área autorizada. Justificación: {e.Justificacion}", notificar: false);
                }
                var sale = d.ToDateTime(hs).AddMinutes(despues);
                if (sale <= ahora && olvida >= 0.01 && !mios.Any(x => x.Tipo == TipoRegistro.Salida)) { db.Registros.Add(Nuevo(TipoRegistro.Salida, sale, EstadoRegistro.SalidaRegistrada)); nuevas++; }
            }
            await db.SaveChangesAsync();
            await Visitas(d);
            if (esHoy) continue;
            var (f, s) = await asistencia.CerrarDia(d, notificar: false);
            db.EjecucionesTarea.Add(new EjecucionTarea { Tarea = $"cierre_dia:{d:yyyy-MM-dd}", Fecha = d, Inicio = reloj.Ahora, Fin = reloj.Ahora, Resultado = $"{f} faltas, {s} salidas omitidas" });
            await db.SaveChangesAsync();
        }
        return $"{nuevas} checadas de demostración";
    }

    /// <summary>Visitas del día en el corporativo. Avanzan solas (esperado → dentro → salió) según la hora; las invitaciones creadas en vivo no se tocan.</summary>
    private async Task Visitas(DateOnly d)
    {
        if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || await db.DiasFestivos.AnyAsync(f => f.Fecha == d && f.SucursalId == null)) return;
        var visitas = await db.Invitaciones.Include(i => i.Acceso).Where(i => i.FechaLocal == d && i.Codigo.StartsWith(PrefijoVisita)).OrderBy(i => i.Id).ToListAsync();
        if (visitas.Count == 0)
        {
            var mty = await db.Sucursales.OrderBy(s => s.Id).FirstAsync();
            string[] numeros = ["GA-0003", "GA-0005", "GA-0012", "GA-0022", "GA-0025", "GA-0026", "GA-0041", "GA-0045"];
            var anfitriones = await db.Colaboradores.Where(c => numeros.Contains(c.Numero)).OrderBy(c => c.Numero).Select(c => c.Id).ToListAsync();
            string[] nombres = ["Ricardo Alanís", "Pamela Vega", "Joel Morales", "Fernanda Cruz", "Gilberto Ortiz", "Mónica Rivera", "Saúl Domínguez", "Lidia Medina", "Karla Romero", "Efraín Aguilar", "Norma Beltrán", "Hugo Salas"];
            string[] motivos = ["Proveedor de insumos", "Auditoría", "Mantenimiento", "Entrevista de trabajo", "Cliente", "Reunión de trabajo"];
            var r = new Random(d.DayNumber); var ini = r.Next(nombres.Length); var n = r.Next(7, 11);
            for (var k = 0; k < n; k++)
            {
                var utc = Zona.AUtc(d.ToDateTime(new TimeOnly(9 + k * 9 / n, r.Next(0, 12) * 5)), Tz);
                var (desde, hasta) = Reglas.VigenciaQr(utc, 30, 120);
                var inv = new InvitacionVisitante
                {
                    Nombre = nombres[(ini + k) % nombres.Length], EmpresaMotivo = motivos[r.Next(motivos.Length)], Telefono = $"8100{r.Next(100000, 999999)}", FechaLlegada = utc, FechaLocal = d,
                    AnfitrionColaboradorId = anfitriones[r.Next(anfitriones.Count)], SucursalId = mty.Id, Codigo = PrefijoVisita + Hash.Aleatorio(12), VigenciaDesde = desde, VigenciaHasta = hasta
                };
                db.Invitaciones.Add(inv); await db.SaveChangesAsync(); visitas.Add(inv);
            }
        }
        var lector = await db.Dispositivos.Where(x => x.Tipo == TipoDispositivo.LectorQr).OrderBy(x => x.Id).Select(x => (int?)x.Id).FirstOrDefaultAsync();
        for (var k = 0; k < visitas.Count; k++)
        {
            var i = visitas[k];
            var entra = i.FechaLlegada.AddMinutes(k % 3 * 4); var sale = entra.AddMinutes(50 + k * 17 % 70);
            if ((d.DayNumber + k) % 9 == 0) // no se presentó
            {
                if (reloj.Ahora > i.VigenciaHasta && i.Estado == EstadoInvitacion.Esperado) i.Estado = EstadoInvitacion.Vencida;
                continue;
            }
            if (i.Acceso is null && i.Estado is EstadoInvitacion.Esperado or EstadoInvitacion.Vencida && i.Acceso is null && reloj.Ahora >= entra)
            {
                i.Acceso = new AccesoVisitante { Entrada = entra, DispositivoId = lector }; i.Estado = EstadoInvitacion.Dentro;
            }
            if (i.Estado == EstadoInvitacion.Dentro && i.Acceso is not null && reloj.Ahora >= sale) { i.Acceso.Salida = sale; i.Estado = EstadoInvitacion.Salio; }
        }
        await db.SaveChangesAsync();
    }

    /// <summary>Las incidencias de más de 4 días ya aparecen atendidas; las recientes quedan por revisar.</summary>
    private async Task ResolverIncidencias(Dictionary<int, Usuario> us, DateOnly hoy)
    {
        var corte = hoy.AddDays(-4);
        var porColaborador = us.Values.ToDictionary(u => u.ColaboradorId!.Value);
        foreach (var i in await db.Incidencias.Include(i => i.Colaborador).Where(i => i.Fecha < corte).ToListAsync())
        {
            var u = i.Colaborador!.SupervisorId is int s ? porColaborador[s] : us[3];
            var justifica = i.Tipo is TipoIncidencia.FueraDeArea or TipoIncidencia.SalidaOmitida || (i.Tipo == TipoIncidencia.Retardo && i.Id % 3 != 0);
            i.Estado = justifica ? EstadoIncidencia.Justificada : EstadoIncidencia.Confirmada;
            if (justifica) i.Justificacion ??= i.Tipo == TipoIncidencia.Retardo ? "Tráfico por accidente vial." : "Avisó a su jefe directo.";
            i.ResueltaPorUsuarioId = u.Id; i.ResueltaEn = Zona.AUtc(i.Fecha.AddDays(1).ToDateTime(new TimeOnly(10, 30)), Tz);
        }
        await db.SaveChangesAsync();
    }

    // ─────────────────────────── Expedientes y fichas ───────────────────────────

    private async Task Documentos(Dictionary<int, Colaborador> col, List<TipoDocumento> tipos, DateOnly hoy)
    {
        // Casos para las alertas: (colaborador, documento) → días para vencer. Negativo = vencido
        var alertas = new Dictionary<(int, string), int>
        {
            [(27, "INE")] = 5, [(38, "Examen médico")] = -6, [(14, "Comprobante de domicilio")] = 3, [(26, "Constancia de capacitación")] = 19,
            [(33, "Examen médico")] = 12, [(39, "INE")] = 24, [(10, "Comprobante de domicilio")] = -2, [(46, "Constancia de capacitación")] = 27,
        };
        var pdf = Semilla.PdfDemo();
        var carpeta = Path.Combine("expedientes", "demo-empresa");
        Directory.CreateDirectory(Path.Combine(almacen.Raiz, carpeta));
        foreach (var (n, c) in col)
        {
            var faltan = n is 21 or 24 ? 4 : rnd.Next(0, 3) == 0 ? rnd.Next(1, 3) : 0; // los de nuevo ingreso van incompletos
            foreach (var t in tipos.Take(tipos.Count - faltan))
            {
                DateOnly? vence = !t.ConVigencia ? null : hoy.AddDays(alertas.TryGetValue((n, t.Nombre), out var dias) ? dias : rnd.Next(90, 900));
                var rel = Path.Combine(carpeta, $"{c.Id}-{t.Id}.pdf");
                await File.WriteAllBytesAsync(Path.Combine(almacen.Raiz, rel), pdf);
                var creado = reloj.Ahora.AddDays(-Math.Min(rnd.Next(10, 300), Math.Max(1, hoy.DayNumber - c.FechaIngreso.DayNumber)));
                db.Documentos.Add(new Documento
                {
                    ColaboradorId = c.Id, TipoDocumentoId = t.Id, FechaVencimiento = vence, CreadoEn = creado,
                    Archivo = new Archivo { NombreOriginal = $"{t.Nombre} - {c.Numero}.pdf", ContentType = "application/pdf", Tamano = pdf.Length, Ruta = rel, Categoria = "expedientes", ColaboradorId = c.Id, CreadoEn = creado }
                });
            }
        }
        await db.SaveChangesAsync();
    }

    private async Task Fichas(Dictionary<int, Colaborador> col, Dictionary<int, Usuario> us, DateOnly hoy)
    {
        DateTime L(int dias, int h, int m) => Zona.AUtc(hoy.AddDays(-dias).ToDateTime(new TimeOnly(h, m)), Tz);
        db.Notas.AddRange(
            new Nota { ColaboradorId = col[26].Id, AutorUsuarioId = us[3].Id, Texto = "Excelente manejo del turno matutino. Candidata al programa de liderazgo.", CreadoEn = L(60, 10, 12) },
            new Nota { ColaboradorId = col[27].Id, AutorUsuarioId = us[3].Id, Texto = "Terminó la capacitación de seguridad industrial con calificación sobresaliente.", CreadoEn = L(35, 12, 40) },
            new Nota { ColaboradorId = col[21].Id, AutorUsuarioId = us[4].Id, Texto = "Nuevo ingreso. Faltan documentos por entregar.", CreadoEn = L(10, 9, 30) });
        void B(int n, string tipo, string titulo, string detalle, int dias, int h, int autor) => db.Bitacora.Add(new EventoBitacora { ColaboradorId = col[n].Id, Tipo = tipo, Titulo = titulo, Detalle = detalle, Fecha = L(dias, h, 15), AutorUsuarioId = us[autor].Id, AutorNombre = us[autor].Nombre });
        foreach (var n in new[] { 26, 27, 25, 14 })
        {
            B(n, "documento", "Se actualizó el documento", "Comprobante de domicilio", 9, 11, 4);
            B(n, "datos", "Se modificaron datos laborales", "Turno", 48, 16, 3);
            B(n, "documento", "Se agregó un documento", "Constancia de situación fiscal", 75, 10, 4);
        }
        B(21, "datos", "Alta de colaborador", "Community Manager · Marketing", 17, 9, 3);
        B(43, "asignacion", "Asignación temporal registrada", "Otra sucursal · Instalación de red en Saltillo", 2, 12, 3);
        await db.SaveChangesAsync();
    }
}
