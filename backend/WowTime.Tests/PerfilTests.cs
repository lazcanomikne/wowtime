using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using WowTime.Api.Data;
using WowTime.Api.Infra;
using WowTime.Api.Services;

namespace WowTime.Tests;

[Collection("api")]
public class PerfilTests(ApiFixture fx)
{
    private const string Correo = "colaborador@wowtime.mx";

    /// <summary>Navegador simulado: llaves propias para descifrar lo que manda el servidor (RFC 8291).</summary>
    private sealed class Navegador
    {
        public readonly ECDiffieHellman Ec = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        public readonly byte[] Auth = RandomNumberGenerator.GetBytes(16);
        public string Endpoint = $"https://fcm.googleapis.com/fcm/send/{Guid.NewGuid():N}";
        public byte[] Publica { get { var p = Ec.ExportParameters(false); return [4, .. p.Q.X!, .. p.Q.Y!]; } }
        public object Suscripcion => new { endpoint = Endpoint, keys = new { p256dh = Hash.Base64Url(Publica), auth = Hash.Base64Url(Auth) } };

        public string Descifrar(byte[] c)
        {
            var sal = c[..16]; int n = c[20]; var servidor = c[21..(21 + n)]; var datos = c[(21 + n)..];
            using var s = ECDiffieHellman.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = servidor[1..33], Y = servidor[33..65] } });
            var secreto = Ec.DeriveRawSecretAgreement(s.PublicKey);
            var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, secreto, 32, Auth, [.. "WebPush: info\0"u8, .. Publica, .. servidor]);
            var llave = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, sal, "Content-Encoding: aes128gcm\0"u8.ToArray());
            var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, sal, "Content-Encoding: nonce\0"u8.ToArray());
            var claro = new byte[datos.Length - 16];
            using var g = new AesGcm(llave, 16);
            g.Decrypt(nonce, datos[..^16], datos[^16..], claro);
            return Encoding.UTF8.GetString(claro).TrimEnd('\0', '\x02');
        }
    }

    private sealed class ServicioPushFalso(HttpStatusCode respuesta) : HttpMessageHandler
    {
        public readonly List<(HttpRequestMessage Peticion, byte[] Cuerpo)> Recibidas = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Recibidas.Add((r, await r.Content!.ReadAsByteArrayAsync(ct)));
            return new HttpResponseMessage(respuesta);
        }
    }

    private static EnviadorPush Enviador(IServiceProvider sp, HttpMessageHandler h) => new(new HttpClient(h), sp.GetRequiredService<IConfiguration>(), sp.GetRequiredService<AppDb>(), sp.GetRequiredService<IReloj>(), NullLogger<EnviadorPush>.Instance);

    private async Task<(Cliente c, string renovacion)> Entrar(string agente)
    {
        var http = fx.Fabrica.CreateClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd(agente);
        var r = await http.PostAsJsonAsync("/api/v1/auth/login", new { email = Correo, password = Semilla.PasswordDemo });
        var j = JsonNode.Parse(await r.Content.ReadAsStringAsync())!;
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", j["tokenAcceso"]!.GetValue<string>());
        return (new Cliente(http), j["tokenRenovacion"]!.GetValue<string>());
    }

    [Fact(DisplayName = "Perfil: la apariencia y los avisos silenciados se guardan por usuario")]
    public async Task Preferencias()
    {
        var c = await fx.Como(Correo);
        await c.Ok(c.Put("/me/preferencias", new { tema = "oscuro", avisosSilenciados = new[] { "cumpleanos", "inventada" } }));
        var p = await c.Ok(c.Get("/me/preferencias"));
        Assert.Equal("oscuro", p["tema"]!.GetValue<string>());
        Assert.Equal("cumpleanos", Assert.Single(p["avisosSilenciados"]!.AsArray())!.GetValue<string>());
        Assert.True(p["push"]!["disponible"]!.GetValue<bool>());
        Assert.Equal(422, (await c.Put("/me/preferencias", new { tema = "rosa" })).status);
        await c.Ok(c.Put("/me/preferencias", new { tema = "auto", avisosSilenciados = Array.Empty<string>() }));
    }

    [Fact(DisplayName = "Perfil: las sesiones se listan por equipo, sobreviven a la renovación y se pueden cerrar")]
    public async Task Sesiones()
    {
        var (pc, _) = await Entrar("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/140.0 Safari/537.36 Edg/140.0");
        var (cel, ren) = await Entrar("Mozilla/5.0 (iPhone; CPU iPhone OS 19_0 like Mac OS X) AppleWebKit/605.1.15 Version/19.0 Mobile/15E148 Safari/604.1");
        var antes = (await cel.Ok(cel.Get("/me/sesiones"))).AsArray();
        var actual = antes.Single(x => x!["actual"]!.GetValue<bool>())!;
        Assert.Equal("iPhone · Safari", actual["dispositivo"]!.GetValue<string>());
        Assert.Contains(antes, x => x!["dispositivo"]!.GetValue<string>() == "Windows · Edge");

        // Renovar conserva la misma sesión, sin duplicarla
        var nuevo = await cel.Ok(cel.Post("/auth/refresh", new { tokenRenovacion = ren }));
        Assert.Equal(antes.Count, (await cel.Ok(cel.Get("/me/sesiones"))).AsArray().Count);

        // Desde la PC se cierra el teléfono: ya no puede renovar
        await pc.Ok(pc.Post("/me/sesiones/cerrar-otras"));
        Assert.Single((await pc.Ok(pc.Get("/me/sesiones"))).AsArray());
        Assert.Equal(401, (await cel.Post("/auth/refresh", new { tokenRenovacion = nuevo["tokenRenovacion"]!.GetValue<string>() })).status);
        Assert.Equal(404, (await pc.Http.DeleteAsync($"/api/v1/me/sesiones/{Guid.NewGuid()}")).StatusCode.GetHashCode());
    }

    [Fact(DisplayName = "Push: el aviso llega cifrado al dispositivo, respeta lo silenciado y no se repite")]
    public async Task Push()
    {
        var c = await fx.Como(Correo);
        var nav = new Navegador();
        await c.Ok(c.Post("/me/push", nav.Suscripcion));
        using var scope = fx.Fabrica.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var uid = await db.Usuarios.Where(u => u.Email == Correo).Select(u => u.Id).FirstAsync();
        await db.Notificaciones.ExecuteUpdateAsync(s => s.SetProperty(n => n.PushPendiente, false));
        await c.Ok(c.Put("/me/preferencias", new { avisosSilenciados = new[] { "cumpleanos" } }));
        var notif = scope.ServiceProvider.GetRequiredService<Notificador>();
        await notif.Enviar(uid, "solicitud_aprobada", "Tu solicitud fue aprobada", "Disfruta", "/solicitudes/1");
        await notif.Enviar(uid, "cumpleanos", "Feliz cumpleaños", null, "/");
        await db.SaveChangesAsync();

        var servicio = new ServicioPushFalso(HttpStatusCode.Created);
        var env = Enviador(scope.ServiceProvider, servicio);
        Assert.Equal(1, await env.ProcesarPendientes());
        Assert.Equal(0, await env.ProcesarPendientes());
        var (pet, cuerpo) = Assert.Single(servicio.Recibidas);
        Assert.Equal(nav.Endpoint, pet.RequestUri!.ToString());
        Assert.StartsWith("vapid", pet.Headers.Authorization!.ToString(), StringComparison.OrdinalIgnoreCase);
        var j = JsonNode.Parse(nav.Descifrar(cuerpo))!;
        Assert.Equal("Tu solicitud fue aprobada", j["titulo"]!.GetValue<string>());
        Assert.Equal("/solicitudes/1", j["enlace"]!.GetValue<string>());

        // 410 = la app se desinstaló: la suscripción se borra
        await notif.Enviar(uid, "incidencia", "Otra", null, "/");
        await db.SaveChangesAsync();
        Assert.Equal(0, await Enviador(scope.ServiceProvider, new ServicioPushFalso(HttpStatusCode.Gone)).ProcesarPendientes());
        Assert.False(await db.SuscripcionesPush.AnyAsync(s => s.Endpoint == nav.Endpoint));
        await c.Ok(c.Put("/me/preferencias", new { avisosSilenciados = Array.Empty<string>() }));
    }

    [Fact(DisplayName = "Push: solo acepta servicios conocidos y al cerrar sesión el dispositivo deja de recibir")]
    public async Task PushSeguro()
    {
        var (c, ren) = await Entrar("Mozilla/5.0 (Linux; Android 16) AppleWebKit/537.36 Chrome/140.0 Mobile Safari/537.36");
        var nav = new Navegador();
        foreach (var malo in new[] { "http://fcm.googleapis.com/x", "https://localhost/x", "https://10.0.0.5/x", "https://fcm.googleapis.com.malo.mx/x", "https://fcm.googleapis.com:8443/x", "https://a@fcm.googleapis.com/x" })
        {
            Assert.False(EnviadorPush.EndpointValido(malo), malo);
            Assert.Equal(422, (await c.Post("/me/push", new { endpoint = malo, keys = new { p256dh = Hash.Base64Url(nav.Publica), auth = Hash.Base64Url(nav.Auth) } })).status);
        }
        await c.Ok(c.Post("/me/push", nav.Suscripcion));
        Assert.True((await c.Ok(c.Get("/me/sesiones"))).AsArray().Single(x => x!["actual"]!.GetValue<bool>())!["notificaciones"]!.GetValue<bool>());
        await c.Ok(c.Post("/auth/logout", new { tokenRenovacion = ren }));
        Assert.False(fx.Servicio(sp => sp.GetRequiredService<AppDb>().SuscripcionesPush.Any(s => s.Endpoint == nav.Endpoint)));
    }
}
