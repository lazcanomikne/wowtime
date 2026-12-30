using System.Net;
using System.Text.Json;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.EntityFrameworkCore;
using WowTime.Api.Data;
using WowTime.Api.Domain;
using WowTime.Api.Infra;

namespace WowTime.Api.Services;

/// <summary>Categorías de aviso que cada persona puede silenciar desde su perfil.</summary>
public static class CategoriasAviso
{
    public static readonly (string Clave, string Nombre, string Descripcion)[] Todas =
    [
        ("solicitudes", "Solicitudes y aprobaciones", "Solicitudes por aprobar y respuestas a las tuyas"),
        ("asistencia", "Asistencia", "Incidencias y verificación facial"),
        ("vencimientos", "Vencimientos", "Días de vacaciones y documentos por vencer"),
        ("visitantes", "Visitantes", "Llegada de tus invitados"),
        ("cumpleanos", "Cumpleaños", "Felicitaciones y cumpleaños del equipo"),
    ];

    public static string? De(string tipo) => tipo switch
    {
        "solicitud_por_aprobar" or "solicitud_aprobada" or "solicitud_rechazada" or "delegacion" or "sin_supervisor" => "solicitudes",
        "incidencia" or "incidencia_resuelta" or "rostro_por_revisar" or "rostro_aprobado" or "rostro_rechazado" => "asistencia",
        "dias_por_vencer" or "documento_por_vencer" => "vencimientos",
        "visitante_llego" => "visitantes",
        "cumpleanos" => "cumpleanos",
        _ => null
    };
}

/// <summary>Nombre corto del equipo a partir del encabezado User-Agent, para la lista de sesiones.</summary>
public static class Equipos
{
    public static string Describir(string? ua)
    {
        if (string.IsNullOrWhiteSpace(ua)) return "Equipo sin identificar";
        bool Tiene(string s) => ua.Contains(s, StringComparison.OrdinalIgnoreCase);
        var sistema = Tiene("iPhone") ? "iPhone" : Tiene("iPad") ? "iPad" : Tiene("Android") ? "Android" : Tiene("Windows") ? "Windows" : Tiene("Mac OS") ? "Mac" : Tiene("Linux") ? "Linux" : "Otro equipo";
        var navegador = Tiene("Edg") ? "Edge" : Tiene("SamsungBrowser") ? "Samsung Internet" : Tiene("OPR/") ? "Opera" : Tiene("Firefox") || Tiene("FxiOS") ? "Firefox"
            : Tiene("Chrome") || Tiene("CriOS") ? "Chrome" : Tiene("Safari") || Tiene("AppleWebKit") ? "Safari" : null;
        return navegador is null ? sistema : $"{sistema} · {navegador}";
    }
}

/// <summary>Envía notificaciones Web Push (cifradas, con llaves VAPID) a los dispositivos suscritos.</summary>
public class EnviadorPush
{
    private readonly AppDb _db;
    private readonly IReloj _reloj;
    private readonly ILogger<EnviadorPush> _log;
    private readonly PushServiceClient? _cliente;

    public string? ClavePublica { get; }
    public bool Disponible => _cliente is not null;

    public EnviadorPush(HttpClient http, IConfiguration cfg, AppDb db, IReloj reloj, ILogger<EnviadorPush> log)
    {
        _db = db; _reloj = reloj; _log = log;
        var publica = cfg["Push:ClavePublica"]; var privada = cfg["Push:ClavePrivada"];
        if (string.IsNullOrWhiteSpace(publica) || string.IsNullOrWhiteSpace(privada)) return;
        ClavePublica = publica;
        _cliente = new PushServiceClient(http)
        {
            DefaultAuthentication = new VapidAuthentication(publica, privada) { Subject = string.IsNullOrWhiteSpace(cfg["Push:Contacto"]) ? "https://wowtime.inovatech.com.mx" : cfg["Push:Contacto"]! },
            AutoRetryAfter = false
        };
    }

    // El servidor llama a la dirección que manda el navegador: solo se aceptan los servicios push conocidos
    private static readonly string[] ServiciosPermitidos = ["fcm.googleapis.com", "push.apple.com", "push.services.mozilla.com", "notify.windows.com"];
    public static bool EndpointValido(string? e) =>
        e is { Length: > 0 and <= 1000 } && Uri.TryCreate(e, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.IsDefaultPort && u.UserInfo.Length == 0
        && ServiciosPermitidos.Any(s => u.Host.Equals(s, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + s, StringComparison.OrdinalIgnoreCase));

    /// <summary>Envía un aviso a todos los dispositivos del usuario. Devuelve cuántos lo aceptaron.</summary>
    public async Task<int> Enviar(int usuarioId, string titulo, string? mensaje, string? enlace, string etiqueta, CancellationToken ct = default)
    {
        if (_cliente is null) return 0;
        var subs = await _db.SuscripcionesPush.Where(s => s.UsuarioId == usuarioId).ToListAsync(ct);
        if (subs.Count == 0) return 0;
        var sinLeer = await _db.Notificaciones.CountAsync(n => n.UsuarioId == usuarioId && !n.Leida, ct);
        var cuerpo = JsonSerializer.Serialize(new { titulo, mensaje, enlace = enlace ?? "/notificaciones", etiqueta, sinLeer });
        var ok = 0;
        foreach (var s in subs)
        {
            var destino = new PushSubscription { Endpoint = s.Endpoint };
            destino.SetKey(PushEncryptionKeyName.P256DH, s.P256dh);
            destino.SetKey(PushEncryptionKeyName.Auth, s.Auth);
            try
            {
                await _cliente.RequestPushMessageDeliveryAsync(destino, new PushMessage(cuerpo) { TimeToLive = 24 * 3600, Urgency = PushMessageUrgency.High }, ct);
                s.UltimoEnvio = _reloj.Ahora;
                ok++;
            }
            catch (PushServiceClientException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                _db.SuscripcionesPush.Remove(s); // el dispositivo desinstaló la app o retiró el permiso
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                _log.LogWarning("No se pudo enviar la notificación push {Id} ({Dispositivo}): {Motivo}", s.Id, s.Dispositivo, ex.Message);
            }
        }
        await _db.SaveChangesAsync(ct);
        return ok;
    }

    /// <summary>Envía los avisos pendientes. Los de más de una hora ya no se mandan: quedan en la campana.</summary>
    public async Task<int> ProcesarPendientes(CancellationToken ct = default)
    {
        var limite = _reloj.Ahora.AddHours(-1);
        await _db.Notificaciones.Where(n => n.PushPendiente && (n.CreadaEn < limite || n.Leida)).ExecuteUpdateAsync(s => s.SetProperty(n => n.PushPendiente, false), ct);
        var pendientes = await _db.Notificaciones.AsNoTracking().Where(n => n.PushPendiente).OrderBy(n => n.Id).Take(200).ToListAsync(ct);
        var enviados = 0;
        foreach (var n in pendientes)
        {
            // Se aparta antes de enviar: dos procesos a la vez no la duplican
            if (await _db.Notificaciones.Where(x => x.Id == n.Id && x.PushPendiente).ExecuteUpdateAsync(s => s.SetProperty(x => x.PushPendiente, false), ct) == 0) continue;
            var u = await _db.Usuarios.AsNoTracking().Where(x => x.Id == n.UsuarioId && x.Activo).Select(x => new { x.AvisosSilenciados }).FirstOrDefaultAsync(ct);
            if (u is null || CategoriasAviso.De(n.Tipo) is string cat && u.AvisosSilenciados.Contains(cat)) continue;
            enviados += await Enviar(n.UsuarioId, n.Titulo, n.Mensaje, n.Enlace, $"n{n.Id}", ct);
        }
        return enviados;
    }
}

/// <summary>Revisa cada 5 segundos si hay avisos por mandar a los dispositivos.</summary>
public class TrabajadorPush(IServiceProvider sp, IConfiguration cfg, ILogger<TrabajadorPush> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (cfg["Tareas:Deshabilitar"] == "true" || string.IsNullOrWhiteSpace(cfg["Push:ClavePrivada"])) return;
        using var t = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await t.WaitForNextTickAsync(ct))
        {
            try
            {
                using var scope = sp.CreateScope();
                await scope.ServiceProvider.GetRequiredService<EnviadorPush>().ProcesarPendientes(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex) { log.LogError(ex, "Error al enviar notificaciones push"); }
        }
    }
}
