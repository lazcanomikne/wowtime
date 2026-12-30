using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using WowTime.Api.Data;
using WowTime.Api.Infra;
using WowTime.Api.Services;

EnvArchivo.Cargar();

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

var cadena = cfg.GetConnectionString("Default") ?? throw new InvalidOperationException("Falta ConnectionStrings__Default en el archivo .env");
builder.Services.AddDbContext<AppDb>(o => o.UseNpgsql(cadena, n => n.MigrationsHistoryTable("__migraciones")));
builder.Services.AddHttpContextAccessor();
if (!string.IsNullOrWhiteSpace(cfg["Reloj:Simular"]))
{
    var simulado = RelojDesplazado.Desde(cfg["Reloj:Simular"]!, "America/Monterrey");
    builder.Services.AddSingleton<IReloj>(simulado);
    Enlaces.Ahora = () => simulado.Ahora;
    Console.WriteLine($"ATENCIÓN: reloj simulado ({cfg["Reloj:Simular"]} hora de Monterrey). Solo para demostraciones.");
}
else builder.Services.AddSingleton<IReloj, RelojSistema>();
builder.Services.AddSingleton<CanalEventos>();
builder.Services.AddScoped<UsuarioActual>();
builder.Services.AddScoped<IUsuarioActualAccessor>(sp => sp.GetRequiredService<UsuarioActual>());
builder.Services.AddScoped<ServicioTokens>();
builder.Services.AddScoped<Bitacora>();
builder.Services.AddScoped<Parametros>();
builder.Services.AddScoped<Notificador>();
builder.Services.AddScoped<Correo>();
builder.Services.AddScoped<Almacen>();
builder.Services.AddScoped<ServicioSaldos>();
builder.Services.AddScoped<MotorAprobaciones>();
builder.Services.AddScoped<ServicioSolicitudes>();
builder.Services.AddScoped<ServicioAsistencia>();
builder.Services.AddScoped<ServicioRostro>();
builder.Services.AddScoped<TareasProgramadas>();
builder.Services.AddScoped<Semilla>();
builder.Services.AddScoped<SemillaEmpresa>();
builder.Services.AddHostedService<TrabajadorTareas>();
builder.Services.AddHttpClient<EnviadorPush>(c => c.Timeout = TimeSpan.FromSeconds(15)).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
builder.Services.AddHostedService<TrabajadorPush>();
builder.Services.AddScoped<WowTime.Api.Services.Integracion.IOrigenInova, WowTime.Api.Services.Integracion.SqlOrigenInova>();
builder.Services.AddScoped<WowTime.Api.Services.Integracion.MigradorInova>();
builder.Services.AddHostedService<WowTime.Api.Services.Integracion.TrabajadorInovaOS>();

builder.Services.Configure<OpcionesJwt>(cfg.GetSection("Jwt"));
var jwtClave = cfg["Jwt:Clave"];
if (string.IsNullOrWhiteSpace(jwtClave) || jwtClave.Length < 32) throw new InvalidOperationException("Jwt__Clave debe tener al menos 32 caracteres (archivo .env).");
Enlaces.Secreto = cfg["Archivos:SecretoEnlaces"] ?? jwtClave;

builder.Services.AddAuthentication(o =>
    {
        o.DefaultScheme = "Mixto";
        o.DefaultChallengeScheme = "Mixto";
    })
    .AddPolicyScheme("Mixto", "Sesión o llave de API", o =>
    {
        o.ForwardDefaultSelector = ctx => ctx.Request.Headers.ContainsKey("X-Api-Key") ? LlaveApiHandler.Esquema : JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = cfg["Jwt:Emisor"] ?? "wowtime", ValidAudience = cfg["Jwt:Emisor"] ?? "wowtime",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtClave)),
            ClockSkew = TimeSpan.FromSeconds(30), NameClaimType = "name", RoleClaimType = System.Security.Claims.ClaimTypes.Role
        };
        o.Events = new JwtBearerEvents
        {
            // El canal de eventos (EventSource) no admite encabezados: acepta el token por query
            OnMessageReceived = ctx =>
            {
                if (ctx.Request.Path.StartsWithSegments("/api/v1/eventos") && ctx.Request.Query.TryGetValue("token", out var t)) ctx.Token = t;
                return Task.CompletedTask;
            }
        };
    })
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, LlaveApiHandler>(LlaveApiHandler.Esquema, null);
builder.Services.AddAuthorization();

var origenes = (cfg["Cors:Origenes"] ?? "http://localhost:5173").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origenes).AllowAnyHeader().AllowAnyMethod()
    .WithExposedHeaders("Content-Disposition").SetPreflightMaxAge(TimeSpan.FromHours(1))));

builder.Services.AddControllers(o => o.Filters.Add(new Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter()))
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        o.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    })
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ValidacionModelo.Respuesta);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "WOW! Time API", Version = "v1",
        Description = "API REST de WOW! Time: asistencia, vacaciones, aprobaciones, visitantes, expedientes y organización. " +
                      "Autenticación por sesión (Bearer) o por llave de API (encabezado X-Api-Key). Todos los errores usan el formato { error: { codigo, mensaje, detalles } }."
    });
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT", Description = "Token de acceso de /auth/login" });
    o.AddSecurityDefinition("LlaveApi", new OpenApiSecurityScheme { Type = SecuritySchemeType.ApiKey, In = ParameterLocation.Header, Name = "X-Api-Key", Description = "Llave de API creada en Configuración" });
    o.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", doc)] = [],
        [new OpenApiSecuritySchemeReference("LlaveApi", doc)] = []
    });
    var xml = Path.Combine(AppContext.BaseDirectory, "WowTime.Api.xml");
    if (File.Exists(xml)) o.IncludeXmlComments(xml);
    o.CustomSchemaIds(t => t.FullName!.Replace("WowTime.Api.", "").Replace("+", "."));
    o.OperationFilter<ResumenesOpenApi>();
    o.SupportNonNullableReferenceTypes();
    o.MapType<DateOnly>(() => new OpenApiSchema { Type = JsonSchemaType.String, Format = "date" });
    o.MapType<TimeOnly>(() => new OpenApiSchema { Type = JsonSchemaType.String, Format = "time" });
});

var app = builder.Build();

// Comandos de consola: migración e importación desde InovaOS (docs/INTEGRACION_INOVAOS.md)
if (args.Contains("migrar-inovaos") || args.Contains("importar-checadas"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDb>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<Semilla>().Catalogos();
    var mig = scope.ServiceProvider.GetRequiredService<WowTime.Api.Services.Integracion.MigradorInova>();
    WowTime.Api.Services.Integracion.InformeMigracion inf;
    if (args.Contains("migrar-inovaos"))
    {
        var o = WowTime.Api.Services.Integracion.OpcionesMigracion.DesdeConfiguracion(cfg);
        o.ImportarChecadas = !args.Contains("--sin-checadas");
        o.CerrarHistorico = !args.Contains("--sin-cierre");
        o.AjustarReglas = !args.Contains("--sin-ajustes");
        inf = await mig.Migrar(o);
    }
    else inf = await mig.ImportarChecadas();
    foreach (var kv in inf.Conteos) Console.WriteLine($"{kv.Key}: {kv.Value}");
    foreach (var a in inf.Avisos) Console.WriteLine($"Aviso: {a}");
    return;
}

// Comando de consola: genera las llaves de notificaciones push para el .env
if (args.Contains("llaves-push"))
{
    using var ec = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
    var k = ec.ExportParameters(true);
    Console.WriteLine($"Push__ClavePublica={Hash.Base64Url([4, .. k.Q.X!, .. k.Q.Y!])}");
    Console.WriteLine($"Push__ClavePrivada={Hash.Base64Url(k.D!)}");
    return;
}

// Comandos de consola: migrar, semilla (empresa de limpieza, la usan las pruebas) y demo (empresa de 50 personas)
if (args.Contains("migrar") || args.Contains("semilla") || args.Contains("demo"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    await db.Database.MigrateAsync();
    Console.WriteLine("Migraciones aplicadas.");
    // Nunca cargar datos ficticios sobre una base con información real migrada de InovaOS
    if ((args.Contains("semilla") || args.Contains("demo")) && cfg.GetConnectionString("Default") != cfg.GetConnectionString("Pruebas")
        && await db.Colaboradores.AnyAsync(c => c.OrigenId != null))
    {
        Console.Error.WriteLine("Esta base tiene datos reales migrados de InovaOS; no se borró nada. Apunta ConnectionStrings__Default a la base de demostración (wowtime).");
        Environment.ExitCode = 1;
        return;
    }
    if (args.Contains("demo") && args.Contains("--contrasena"))
        Console.WriteLine($"Contraseña de Demo__Password aplicada a {await scope.ServiceProvider.GetRequiredService<SemillaEmpresa>().CambiarContrasena()} cuentas.");
    else if (args.Contains("demo"))
    {
        await scope.ServiceProvider.GetRequiredService<SemillaEmpresa>().Cargar(args.Contains("--reiniciar"));
        Console.WriteLine("Empresa de demostración cargada: 50 colaboradores.");
    }
    else if (args.Contains("semilla"))
    {
        await scope.ServiceProvider.GetRequiredService<Semilla>().Cargar(args.Contains("--reiniciar"));
        Console.WriteLine("Datos de demostración cargados.");
    }
    return;
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    await EsperarBase(db, app.Logger);
    if (cfg["Db:MigrarAlIniciar"] != "false") await db.Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<Semilla>().Catalogos();
}

app.UseMiddleware<ErroresMiddleware>();
if (cfg["Https:Redirigir"] == "true") app.UseHttpsRedirection();
app.UseCors();
app.UseSwagger(o => o.RouteTemplate = "api/docs/{documentName}/openapi.json");
app.UseSwaggerUI(o =>
{
    o.RoutePrefix = "api/docs";
    o.SwaggerEndpoint("/api/docs/v1/openapi.json", "WOW! Time API v1");
    o.DocumentTitle = "WOW! Time API";
});
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/", () => Results.Redirect("/api/docs")).AllowAnonymous().ExcludeFromDescription();
app.MapGet("/api/v1/salud", () => Results.Ok(new { estado = "ok", hora = DateTime.UtcNow })).AllowAnonymous().WithTags("Sistema");

app.Run();

// Al reiniciar el servidor, IIS puede arrancar antes que PostgreSQL: espera hasta 90 s (el límite de arranque de IIS es de 120 s).
// Los demás errores (contraseña, base inexistente) no se esperan: los reporta la migración.
static async Task EsperarBase(AppDb db, ILogger log)
{
    var limite = DateTime.UtcNow.AddSeconds(90);
    while (true)
    {
        try { var con = db.Database.GetDbConnection(); await con.OpenAsync(); await con.CloseAsync(); return; }
        catch (Npgsql.NpgsqlException ex) when (ex.IsTransient && DateTime.UtcNow < limite)
        {
            log.LogWarning("PostgreSQL aún no responde; se reintenta en 3 s. {Motivo}", ex.Message);
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
        catch (Npgsql.NpgsqlException) { return; }
    }
}

public partial class Program;

/// <summary>Carga variables desde un archivo .env (no versionado) si existe.</summary>
public static class EnvArchivo
{
    public static void Cargar()
    {
        foreach (var dir in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory, Path.Combine(Directory.GetCurrentDirectory(), "..") })
        {
            var f = Path.Combine(dir, ".env");
            if (!File.Exists(f)) continue;
            foreach (var linea in File.ReadAllLines(f))
            {
                var l = linea.Trim();
                if (l.Length == 0 || l.StartsWith('#')) continue;
                var i = l.IndexOf('=');
                if (i <= 0) continue;
                var k = l[..i].Trim();
                var v = l[(i + 1)..].Trim().Trim('"');
                if (Environment.GetEnvironmentVariable(k) is null) Environment.SetEnvironmentVariable(k, v);
            }
            return;
        }
    }
}
