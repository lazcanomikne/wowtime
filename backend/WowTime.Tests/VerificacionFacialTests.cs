using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WowTime.Api.Data;
using WowTime.Api.Domain;
using WowTime.Api.Infra;
using WowTime.Api.Services;

namespace WowTime.Tests;

/// <summary>Verificación facial: consentimiento, revisión de RH y comparación del rostro al checar.</summary>
[Collection("api")]
public class VerificacionFacialTests(ApiFixture fx)
{
    private const string Rh = "rh@wowtime.mx";

    /// <summary>Patrones sintéticos: el mismo "rostro" con ruido pequeño coincide; uno distinto no.</summary>
    private static float[] Patron(int semilla, float ruido = 0, int ruidoSemilla = 99)
    {
        var r = new Random(semilla); var n = new Random(ruidoSemilla);
        return Enumerable.Range(0, 1024).Select(_ => (float)(r.NextDouble() * 2 - 1) + (float)((n.NextDouble() * 2 - 1) * ruido)).ToArray();
    }

    [Fact(DisplayName = "La similitud del servidor usa la misma fórmula que la librería del teléfono")]
    public void Similitud_ComoHuman()
    {
        var cero = new float[128];
        Assert.Equal(1, ServicioRostro.Similitud(cero, cero));
        // suma de cuadrados 128 → distancia 3200 → raíz 56.57 → (1 − 0.5657 − 0.2) / 0.6 = 0.39
        Assert.Equal(0.39, ServicioRostro.Similitud(cero, Enumerable.Repeat(1f, 128).ToArray()));
        Assert.Equal(0, ServicioRostro.Similitud(cero, new float[64]));
        Assert.True(ServicioRostro.Similitud(Patron(1), Patron(1, 0.03f)) >= 0.9);
        Assert.Equal(0, ServicioRostro.Similitud(Patron(1), Patron(2)));
    }

    /// <summary>Colaborador del equipo de RH sin usuario: se le crea uno con la contraseña de demostración y esquema que exige rostro.</summary>
    private (string email, int id) Preparar() => fx.Servicio(sp =>
    {
        var db = sp.GetRequiredService<AppDb>();
        var conUsuario = db.Usuarios.Where(u => u.ColaboradorId != null).Select(u => u.ColaboradorId!.Value).ToList();
        var c = db.Colaboradores.Include(x => x.Esquema).Where(x => x.Estatus == EstatusColaborador.Activo && !conUsuario.Contains(x.Id) && x.Esquema != null)
            .OrderBy(x => x.Id).First();
        var email = $"rostro.{c.Id}@prueba.mx";
        db.Usuarios.Add(new Usuario { ColaboradorId = c.Id, Email = email, Nombre = c.NombreCompleto, PasswordHash = Hash.Password(Semilla.PasswordDemo), Roles = [Roles.Colaborador], Sucursales = [c.SucursalId] });
        c.Esquema!.Modalidad = Modalidad.Presencial; c.Esquema.RegistroPermitido = MetodoRegistro.TerminalYApp; c.Esquema.RequiereFoto = false; c.Esquema.RequiereRostro = true;
        db.Registros.Where(r => r.ColaboradorId == c.Id).ExecuteDelete();
        db.Asignaciones.Where(a => a.ColaboradorId == c.Id).ExecuteDelete();
        db.SaveChanges();
        return (email, c.Id);
    });

    private static async Task<int> SubirFoto(Cliente c)
    {
        using var form = new MultipartFormDataContent();
        var img = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 0xFF, 0xD9]);
        img.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(img, "archivo", "rostro.jpg");
        var r = await c.Http.PostAsync("/api/v1/archivos/evidencia", form);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return JsonNode.Parse(await r.Content.ReadAsStringAsync())!["id"]!.GetValue<int>();
    }

    private static void Error((int status, JsonNode? cuerpo) r, int status, string codigo)
    {
        Assert.True(r.status == status, $"Se esperaba {status} y llegó {r.status}: {r.cuerpo?.ToJsonString()}");
        Assert.Equal(codigo, r.cuerpo!["error"]!["codigo"]!.GetValue<string>());
    }

    [Fact(DisplayName = "Registro facial con consentimiento, aprobación de RH y checada verificada")]
    public async Task Flujo_Completo()
    {
        var (email, id) = Preparar();
        var c = await fx.Como(email);
        var j = await c.Ok(c.Get("/asistencia/jornada-hoy"));
        Assert.True(j["jornada"]!["requiereRostro"]!.GetValue<bool>());
        var area = j["jornada"]!["area"]!;
        double lat = area["latitud"]!.GetValue<double>(), lng = area["longitud"]!.GetValue<double>();
        var rostro = Patron(10);
        object Checada(float[] patron, bool vivo, int? foto) => new
        {
            latitud = lat, longitud = lng, precision = 8, fotoArchivoId = foto,
            rostro = new { descriptor = patron, modelo = ServicioRostro.Modelo, vivo }
        };

        // Sin registro facial no puede checar
        Error(await c.Post("/asistencia/registros", Checada(rostro, true, await SubirFoto(c))), 422, "rostro_sin_registro");

        var mio = await c.Ok(c.Get("/rostro/mio"));
        Assert.Null(mio["registro"]);
        var version = mio["aviso"]!["version"]!.GetValue<string>();
        Assert.False(string.IsNullOrWhiteSpace(mio["aviso"]!["texto"]!.GetValue<string>()));

        // Sin aceptar el aviso de privacidad no se guarda nada
        var foto = await SubirFoto(c);
        Error(await c.Post("/rostro/mio", new { descriptor = rostro, modelo = ServicioRostro.Modelo, fotoArchivoId = foto, aceptaAviso = false, versionAviso = version, vivo = true }), 422, "aviso_requerido");
        Error(await c.Post("/rostro/mio", new { descriptor = rostro, modelo = "otro", fotoArchivoId = foto, aceptaAviso = true, versionAviso = version, vivo = true }), 422, "rostro_modelo");
        var reg = await c.Ok(c.Post("/rostro/mio", new { descriptor = rostro, modelo = ServicioRostro.Modelo, fotoArchivoId = foto, aceptaAviso = true, versionAviso = version, vivo = true }));
        Assert.Equal("Pendiente", reg["estado"]!.GetValue<string>());

        // Pendiente de revisión: otro rostro no pasa; el suyo sí, y la checada queda por confirmar
        Error(await c.Post("/asistencia/registros", Checada(Patron(20), true, await SubirFoto(c))), 422, "rostro_no_coincide");
        var entrada = await c.Ok(c.Post("/asistencia/registros", Checada(rostro, true, await SubirFoto(c))));
        Assert.Equal("Entrada", entrada["tipo"]!.GetValue<string>());
        Assert.Null(entrada["rostroVerificado"]);
        Assert.NotNull(entrada["similitudRostro"]);
        bool? Verificada() => fx.Servicio(sp => sp.GetRequiredService<AppDb>().Registros.First(r => r.ColaboradorId == id && r.Tipo == TipoRegistro.Entrada).RostroVerificado);
        Assert.Null(Verificada());

        // El colaborador no puede aprobarse; RH sí, y ve la foto de referencia
        var (sinPermiso, _) = await c.Post($"/colaboradores/{id}/rostro/aprobar");
        Assert.Equal(403, sinPermiso);
        var rh = await fx.Como(Rh);
        var ver = await rh.Ok(rh.Get($"/colaboradores/{id}/rostro"));
        Assert.NotNull(ver["registro"]!["fotoUrl"]);
        Assert.True(ver["requiereRostro"]!.GetValue<bool>());
        Assert.Equal("Aprobado", (await rh.Ok(rh.Post($"/colaboradores/{id}/rostro/aprobar")))["estado"]!.GetValue<string>());
        Assert.True(Verificada()); // al aprobar, la checada pendiente queda verificada
        var (otraVez, _) = await rh.Post($"/colaboradores/{id}/rostro/aprobar");
        Assert.Equal(409, otraVez);

        // Otro rostro, sin prueba de vida o sin foto: se rechaza y el intento queda en la bitácora
        Error(await c.Post("/asistencia/registros", Checada(Patron(20), true, await SubirFoto(c))), 422, "rostro_no_coincide");
        Error(await c.Post("/asistencia/registros", Checada(rostro, false, await SubirFoto(c))), 422, "rostro_sin_vida");
        Error(await c.Post("/asistencia/registros", Checada(rostro, true, null)), 422, "foto_requerida");
        Assert.Equal(3, fx.Servicio(sp => sp.GetRequiredService<AppDb>().Bitacora.Count(b => b.ColaboradorId == id && b.Titulo == "Verificación facial fallida")));

        // El mismo rostro (con variación natural) sí registra la salida
        var ok = await c.Ok(c.Post("/asistencia/registros", Checada(Patron(10, 0.03f, 7), true, await SubirFoto(c))));
        Assert.Equal("Salida", ok["tipo"]!.GetValue<string>());
        Assert.True(ok["rostroVerificado"]!.GetValue<bool>());
        Assert.True(ok["similitudRostro"]!.GetValue<double>() >= 0.9);

        // Retirar el consentimiento borra el patrón y la foto de referencia
        var r = await c.Http.DeleteAsync("/api/v1/rostro/mio");
        Assert.Equal(204, (int)r.StatusCode);
        fx.Servicio(sp =>
        {
            var db = sp.GetRequiredService<AppDb>();
            Assert.False(db.Rostros.Any(x => x.ColaboradorId == id));
            Assert.Null(db.Archivos.Find(foto));
            return 0;
        });
        Assert.Null((await c.Ok(c.Get("/rostro/mio")))["registro"]);
    }

    [Fact(DisplayName = "RH rechaza un registro facial con motivo y no puede revisar el suyo")]
    public async Task Rechazo_Y_PropioRegistro()
    {
        var (email, id) = Preparar();
        var c = await fx.Como(email);
        var version = (await c.Ok(c.Get("/rostro/mio")))["aviso"]!["version"]!.GetValue<string>();
        await c.Ok(c.Post("/rostro/mio", new { descriptor = Patron(30), modelo = ServicioRostro.Modelo, fotoArchivoId = await SubirFoto(c), aceptaAviso = true, versionAviso = version, vivo = true }));

        var area = (await c.Ok(c.Get("/asistencia/jornada-hoy")))["jornada"]!["area"]!;
        await c.Ok(c.Post("/asistencia/registros", new { latitud = area["latitud"]!.GetValue<double>(), longitud = area["longitud"]!.GetValue<double>(), precision = 8, fotoArchivoId = await SubirFoto(c), rostro = new { descriptor = Patron(30), modelo = ServicioRostro.Modelo, vivo = true } }));

        var rh = await fx.Como(Rh);
        Error(await rh.Post($"/colaboradores/{id}/rostro/rechazar", new { motivo = " " }), 422, "validacion");
        var rech = await rh.Ok(rh.Post($"/colaboradores/{id}/rostro/rechazar", new { motivo = "La foto no corresponde a la persona." }));
        Assert.Equal("Rechazado", rech["estado"]!.GetValue<string>());
        Assert.Null(rech["fotoUrl"]);
        var mio = await c.Ok(c.Get("/rostro/mio"));
        Assert.Equal("La foto no corresponde a la persona.", mio["registro"]!["motivoRechazo"]!.GetValue<string>());
        Assert.Empty(fx.Servicio(sp => sp.GetRequiredService<AppDb>().Rostros.First(x => x.ColaboradorId == id).Descriptor));

        // La checada hecha con ese registro queda como no verificada
        Assert.False(fx.Servicio(sp => sp.GetRequiredService<AppDb>().Registros.First(x => x.ColaboradorId == id).RostroVerificado));

        // RH registra su propio rostro: otra persona debe aprobarlo
        var propio = await rh.Ok(rh.Get("/rostro/mio"));
        await rh.Ok(rh.Post("/rostro/mio", new { descriptor = Patron(40), modelo = ServicioRostro.Modelo, fotoArchivoId = await SubirFoto(rh), aceptaAviso = true, versionAviso = propio["aviso"]!["version"]!.GetValue<string>(), vivo = true }));
        var rhId = fx.Servicio(sp => sp.GetRequiredService<AppDb>().Usuarios.First(u => u.Email == Rh).ColaboradorId!.Value);
        Error(await rh.Post($"/colaboradores/{rhId}/rostro/aprobar"), 403, "sin_permiso");
        Assert.False((await rh.Ok(rh.Get($"/colaboradores/{rhId}/rostro")))["puedeRevisar"]!.GetValue<bool>());
        await rh.Http.DeleteAsync("/api/v1/rostro/mio");
    }
}
