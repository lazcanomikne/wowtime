using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WowTime.Api.Domain;
using WowTime.Api.Infra;
using WowTime.Api.Services;

namespace WowTime.Api.Controllers;

/// <summary>Verificación facial: registro del rostro con consentimiento, revisión de RH y retiro del consentimiento.</summary>
[Tags("Verificación facial")]
public class RostroController : ApiBase
{
    private ServicioRostro Rostros => Svc<ServicioRostro>();

    private static object Dto(RostroColaborador r) => new
    {
        r.Estado, EstadoTexto = r.Estado switch { EstadoRostro.Pendiente => "Pendiente de revisión", EstadoRostro.Aprobado => "Aprobado", _ => "Rechazado" },
        r.ConsentimientoEn, r.VersionAviso, r.RevisadoEn, r.MotivoRechazo, r.Modelo,
        ModeloVigente = r.Modelo == ServicioRostro.Modelo || r.Estado == EstadoRostro.Rechazado,
        FotoUrl = Enlaces.Archivo(r.FotoArchivoId)
    };

    private async Task<bool> Requiere(int colaboradorId) =>
        await Db.Esquemas.Where(e => e.ColaboradorId == colaboradorId).Select(e => e.RequiereRostro).FirstOrDefaultAsync();

    /// <summary>Estado del registro facial del usuario en sesión y aviso de privacidad vigente.</summary>
    [HttpGet("rostro/mio"), Permiso(Permisos.AsistenciaRegistrar)]
    public async Task<object> Mio()
    {
        var cid = Yo.ColaboradorIdRequerido;
        var r = await Db.Rostros.AsNoTracking().FirstOrDefaultAsync(x => x.ColaboradorId == cid);
        return new
        {
            Registro = r is null ? null : Dto(r), RequiereRostro = await Requiere(cid), ServicioRostro.Modelo,
            Aviso = new { Version = ServicioRostro.VersionAviso, Texto = ServicioRostro.TextoAviso }
        };
    }

    public record RegistroRostroDto(float[] Descriptor, string Modelo, int FotoArchivoId, bool AceptaAviso, string VersionAviso, bool Vivo);

    /// <summary>Registra (o rehace) el rostro del usuario en sesión. Exige aceptar el aviso de privacidad y queda pendiente de revisión de RH.</summary>
    [HttpPost("rostro/mio"), Permiso(Permisos.AsistenciaRegistrar)]
    public async Task<object> Registrar(RegistroRostroDto d)
    {
        var cid = Yo.ColaboradorIdRequerido;
        if (!d.AceptaAviso || d.VersionAviso != ServicioRostro.VersionAviso)
            throw new ApiException(422, "aviso_requerido", "Para registrar tu rostro debes leer y aceptar el aviso de privacidad vigente.");
        if (!d.Vivo) throw new ApiException(422, "rostro_sin_vida", "No pudimos confirmar que hay una persona frente a la cámara. Intenta de nuevo y parpadea cuando se te pida.");
        ServicioRostro.ValidarDescriptor(d.Descriptor, d.Modelo);
        var foto = await Db.Archivos.FindAsync(d.FotoArchivoId);
        if (foto is null || foto.ColaboradorId != cid || !foto.ContentType.StartsWith("image/")) throw ApiException.Validacion("La foto de referencia no es válida.");

        var r = await Db.Rostros.FirstOrDefaultAsync(x => x.ColaboradorId == cid);
        if (r is null) { r = new RostroColaborador { ColaboradorId = cid }; Db.Rostros.Add(r); }
        else if (r.FotoArchivoId is int anterior && anterior != foto.Id) await Rostros.BorrarFoto(anterior);
        r.Descriptor = d.Descriptor; r.Modelo = d.Modelo; r.FotoArchivoId = foto.Id; r.Estado = EstadoRostro.Pendiente;
        r.ConsentimientoEn = Reloj.Ahora; r.VersionAviso = d.VersionAviso;
        r.RevisadoPorUsuarioId = null; r.RevisadoEn = null; r.MotivoRechazo = null;
        Bitacora.Registrar(cid, "seguridad", "Registro facial enviado", $"Aceptó el aviso de privacidad del {ServicioRostro.VersionAviso}; pendiente de revisión de RH");
        await Db.SaveChangesAsync();

        var c = await Db.Colaboradores.FindAsync(cid);
        await Svc<Notificador>().EnviarARol(Roles.RecursosHumanos, c!.SucursalId, "rostro_por_revisar", $"Registro facial por revisar: {c.NombreCompleto}",
            "Confirma que la foto es de la persona y aprueba el registro.", $"/colaboradores/{cid}?tab=laborales", $"rostro:{r.Id}:{Reloj.Ahora.Ticks}", Yo.UsuarioId is int u ? [u] : null);
        await Db.SaveChangesAsync();
        return Dto(r);
    }

    /// <summary>Retira el consentimiento: borra el patrón facial y la foto de referencia del usuario en sesión.</summary>
    [HttpDelete("rostro/mio"), Permiso(Permisos.AsistenciaRegistrar)]
    public async Task<IActionResult> Retirar()
    {
        await Rostros.Eliminar(Yo.ColaboradorIdRequerido, "El colaborador retiró su consentimiento");
        return NoContent();
    }

    /// <summary>Registro facial de un colaborador, con la foto de referencia (RH).</summary>
    [HttpGet("colaboradores/{id:int}/rostro"), Permiso(Permisos.ColaboradoresEditar)]
    public async Task<object> DeColaborador(int id)
    {
        await ColaboradorVisible(id, true);
        var r = await Db.Rostros.AsNoTracking().FirstOrDefaultAsync(x => x.ColaboradorId == id);
        return new { Registro = r is null ? null : Dto(r), RequiereRostro = await Requiere(id), PuedeRevisar = Yo.ColaboradorId != id };
    }

    private async Task<RostroColaborador> Pendiente(int id)
    {
        await ColaboradorVisible(id, true);
        if (Yo.ColaboradorId == id) throw new ApiException(403, "sin_permiso", "No puedes revisar tu propio registro facial; debe hacerlo otra persona de RH.");
        var r = await Db.Rostros.FirstOrDefaultAsync(x => x.ColaboradorId == id) ?? throw ApiException.NoEncontrado("El registro facial");
        if (r.Estado != EstadoRostro.Pendiente) throw ApiException.Conflicto("El registro facial ya fue revisado.");
        return r;
    }

    /// <summary>Cierra las checadas hechas con este registro mientras estaba en revisión. Devuelve cuántas fueron.</summary>
    private Task<int> ResolverChecadas(RostroColaborador r, bool verificado) => Db.Registros
        .Where(x => x.ColaboradorId == r.ColaboradorId && x.SimilitudRostro != null && x.RostroVerificado == null && x.FechaHora >= r.ConsentimientoEn)
        .ExecuteUpdateAsync(u => u.SetProperty(x => x.RostroVerificado, verificado));

    /// <summary>Aprueba el registro facial después de confirmar que la foto es de la persona.</summary>
    [HttpPost("colaboradores/{id:int}/rostro/aprobar"), Permiso(Permisos.ColaboradoresEditar)]
    public async Task<object> Aprobar(int id)
    {
        var r = await Pendiente(id);
        r.Estado = EstadoRostro.Aprobado; r.RevisadoPorUsuarioId = Yo.UsuarioId; r.RevisadoEn = Reloj.Ahora;
        await ResolverChecadas(r, true);
        Bitacora.Registrar(id, "seguridad", "Registro facial aprobado", $"Aprobado por {Yo.Nombre}");
        await Svc<Notificador>().EnviarAColaborador(id, "rostro_aprobado", "Tu registro facial fue aprobado", "Tus checadas con reconocimiento facial quedan verificadas.", "/perfil#rostro");
        await Db.SaveChangesAsync();
        return Dto(r);
    }

    public record RechazoRostroDto(string Motivo);

    /// <summary>Rechaza el registro facial (por ejemplo, la foto no es de la persona). Borra el patrón y la foto; el colaborador puede volver a registrarse.</summary>
    [HttpPost("colaboradores/{id:int}/rostro/rechazar"), Permiso(Permisos.ColaboradoresEditar)]
    public async Task<object> Rechazar(int id, RechazoRostroDto d)
    {
        if (string.IsNullOrWhiteSpace(d.Motivo)) throw ApiException.Validacion("Escribe el motivo del rechazo.");
        var r = await Pendiente(id);
        if (r.FotoArchivoId is int f) await Rostros.BorrarFoto(f);
        r.FotoArchivoId = null; r.Descriptor = [];
        r.Estado = EstadoRostro.Rechazado; r.RevisadoPorUsuarioId = Yo.UsuarioId; r.RevisadoEn = Reloj.Ahora; r.MotivoRechazo = d.Motivo.Trim();
        var sinVerificar = await ResolverChecadas(r, false);
        Bitacora.Registrar(id, "seguridad", "Registro facial rechazado", $"{Yo.Nombre}: {r.MotivoRechazo}{(sinVerificar > 0 ? $" · {sinVerificar} checadas quedaron como no verificadas" : "")}");
        await Svc<Notificador>().EnviarAColaborador(id, "rostro_rechazado", "Tu registro facial fue rechazado", r.MotivoRechazo, "/perfil#rostro");
        await Db.SaveChangesAsync();
        return Dto(r);
    }

    /// <summary>Elimina el registro facial del colaborador (patrón y foto).</summary>
    [HttpDelete("colaboradores/{id:int}/rostro"), Permiso(Permisos.ColaboradoresEditar)]
    public async Task<IActionResult> Eliminar(int id)
    {
        await ColaboradorVisible(id, true);
        await Rostros.Eliminar(id, $"Eliminado por {Yo.Nombre}");
        return NoContent();
    }
}
