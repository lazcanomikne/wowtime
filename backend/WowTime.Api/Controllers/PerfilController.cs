using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WowTime.Api.Domain;
using WowTime.Api.Infra;
using WowTime.Api.Services;

namespace WowTime.Api.Controllers;

/// <summary>Preferencias, sesiones abiertas y dispositivos con notificaciones del usuario en sesión.</summary>
[Tags("Perfil")]
public class PerfilController : ApiBase
{
    private static readonly string[] Temas = ["auto", "claro", "oscuro"];

    /// <summary>Apariencia, avisos silenciados y disponibilidad de notificaciones push.</summary>
    [HttpGet("me/preferencias")]
    public async Task<object> Preferencias()
    {
        var u = await Db.Usuarios.FindAsync(Yo.UsuarioIdRequerido) ?? throw ApiException.NoEncontrado("El usuario");
        var push = Svc<EnviadorPush>();
        return new
        {
            u.Tema, u.AvisosSilenciados,
            Categorias = CategoriasAviso.Todas.Select(c => new { c.Clave, c.Nombre, c.Descripcion }),
            Push = new { push.Disponible, push.ClavePublica, Dispositivos = await Db.SuscripcionesPush.CountAsync(s => s.UsuarioId == u.Id) }
        };
    }

    public record PreferenciasDto(string? Tema, string[]? AvisosSilenciados);

    /// <summary>Guarda la apariencia y los avisos silenciados. Lo que no se manda no cambia.</summary>
    [HttpPut("me/preferencias")]
    public async Task<IActionResult> GuardarPreferencias(PreferenciasDto d)
    {
        var u = await Db.Usuarios.FindAsync(Yo.UsuarioIdRequerido) ?? throw ApiException.NoEncontrado("El usuario");
        if (d.Tema is not null)
        {
            if (!Temas.Contains(d.Tema)) throw ApiException.Validacion("La apariencia debe ser auto, claro u oscuro.");
            u.Tema = d.Tema;
        }
        if (d.AvisosSilenciados is not null)
            u.AvisosSilenciados = CategoriasAviso.Todas.Select(c => c.Clave).Where(d.AvisosSilenciados.Contains).ToArray();
        await Db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Equipos con la sesión abierta.</summary>
    [HttpGet("me/sesiones")]
    public async Task<object> Sesiones()
    {
        var uid = Yo.UsuarioIdRequerido; var ahora = Reloj.Ahora;
        var filas = await Db.TokensRenovacion.Where(t => t.UsuarioId == uid && t.RevocadoEn == null && t.Expira > ahora && t.SesionId != Guid.Empty)
            .Select(t => new { t.SesionId, t.Dispositivo, t.InicioSesion, t.CreadoEn }).ToListAsync();
        var conPush = await Db.SuscripcionesPush.Where(s => s.UsuarioId == uid).Select(s => s.SesionId).ToListAsync();
        return filas.GroupBy(f => f.SesionId).Select(g => g.OrderByDescending(x => x.CreadoEn).First())
            .Select(f => new { Id = f.SesionId, Dispositivo = f.Dispositivo ?? "Equipo sin identificar", Inicio = f.InicioSesion, UltimoUso = f.CreadoEn, Actual = f.SesionId == Yo.SesionId, Notificaciones = conPush.Contains(f.SesionId) })
            .OrderByDescending(x => x.Actual).ThenByDescending(x => x.UltimoUso);
    }

    /// <summary>Cierra la sesión de un equipo. Su acceso termina al vencer el token vigente (15 minutos como máximo).</summary>
    [HttpDelete("me/sesiones/{id:guid}")]
    public async Task<IActionResult> CerrarSesion(Guid id)
    {
        if (await Cerrar(s => s == id) == 0) throw ApiException.NoEncontrado("La sesión");
        return NoContent();
    }

    /// <summary>Cierra las sesiones de todos los demás equipos.</summary>
    [HttpPost("me/sesiones/cerrar-otras")]
    public async Task<object> CerrarOtras() { var actual = Yo.SesionId; return new { Cerradas = await Cerrar(s => s != actual) }; }

    private async Task<int> Cerrar(Func<Guid, bool> cual)
    {
        var uid = Yo.UsuarioIdRequerido;
        var vigentes = (await Db.TokensRenovacion.Where(t => t.UsuarioId == uid && t.RevocadoEn == null).ToListAsync()).Where(t => cual(t.SesionId)).ToList();
        foreach (var t in vigentes) t.RevocadoEn = Reloj.Ahora;
        var ids = vigentes.Select(t => t.SesionId).Distinct().ToArray();
        if (ids.Length > 0) Bitacora.Registrar(Yo.ColaboradorId, "seguridad", ids.Length == 1 ? "Se cerró la sesión de otro equipo" : $"Se cerraron {ids.Length} sesiones de otros equipos", null);
        await Db.SaveChangesAsync();
        await Db.SuscripcionesPush.Where(s => s.UsuarioId == uid && ids.Contains(s.SesionId)).ExecuteDeleteAsync();
        return ids.Length;
    }

    public record LlavesPushDto(string P256dh, string Auth);
    public record SuscripcionDto(string Endpoint, LlavesPushDto Keys);

    /// <summary>Activa las notificaciones push en este dispositivo.</summary>
    [HttpPost("me/push")]
    public async Task<IActionResult> Suscribir(SuscripcionDto d)
    {
        var uid = Yo.UsuarioIdRequerido;
        if (!Svc<EnviadorPush>().Disponible) throw ApiException.Validacion("Las notificaciones push no están configuradas en el servidor.");
        if (!EnviadorPush.EndpointValido(d.Endpoint) || !Llave(d.Keys?.P256dh, 65) || !Llave(d.Keys?.Auth, 16)) throw ApiException.Validacion("La suscripción del navegador no es válida.");
        var s = await Db.SuscripcionesPush.FirstOrDefaultAsync(x => x.Endpoint == d.Endpoint);
        if (s is null)
        {
            s = new SuscripcionPush { Endpoint = d.Endpoint, CreadaEn = Reloj.Ahora };
            Db.SuscripcionesPush.Add(s);
            // Tope de equipos por persona: sale el más antiguo
            var otros = await Db.SuscripcionesPush.Where(x => x.UsuarioId == uid).OrderByDescending(x => x.CreadaEn).Skip(9).ToListAsync();
            Db.SuscripcionesPush.RemoveRange(otros);
        }
        (s.UsuarioId, s.SesionId, s.P256dh, s.Auth, s.Dispositivo) = (uid, Yo.SesionId, d.Keys!.P256dh, d.Keys.Auth, Equipos.Describir(Request.Headers.UserAgent));
        await Db.SaveChangesAsync();
        return NoContent();
    }

    private static bool Llave(string? v, int bytes)
    {
        if (v is not { Length: > 0 and < 200 }) return false;
        try { return Convert.FromBase64String(v.Replace('-', '+').Replace('_', '/').PadRight((v.Length + 3) / 4 * 4, '=')).Length == bytes; }
        catch (FormatException) { return false; }
    }

    public record BajaDto(string Endpoint);

    /// <summary>Desactiva las notificaciones push en este dispositivo.</summary>
    [HttpPost("me/push/baja")]
    public async Task<IActionResult> Baja(BajaDto d)
    {
        var uid = Yo.UsuarioIdRequerido;
        await Db.SuscripcionesPush.Where(s => s.UsuarioId == uid && s.Endpoint == d.Endpoint).ExecuteDeleteAsync();
        return NoContent();
    }

    /// <summary>Manda una notificación de prueba a los dispositivos propios.</summary>
    [HttpPost("me/push/prueba")]
    public async Task<object> Prueba()
    {
        var n = await Svc<EnviadorPush>().Enviar(Yo.UsuarioIdRequerido, "Notificaciones activadas", "Así te llegarán los avisos de WOW! Time.", "/notificaciones", "prueba");
        if (n == 0) throw ApiException.Validacion("Ningún dispositivo recibió la prueba. Desactiva y vuelve a activar las notificaciones.");
        return new { Enviadas = n };
    }
}
