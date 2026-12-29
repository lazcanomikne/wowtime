using Microsoft.EntityFrameworkCore;
using WowTime.Api.Data;
using WowTime.Api.Domain;
using WowTime.Api.Infra;

namespace WowTime.Api.Services;

/// <summary>
/// Verificación facial. El teléfono detecta el rostro, hace la prueba de vida y calcula un patrón numérico (descriptor);
/// el servidor guarda el patrón aprobado y decide si el de cada checada coincide. Ver docs/VERIFICACION_FACIAL.md.
/// </summary>
public class ServicioRostro(AppDb db, Almacen almacen, Bitacora bitacora)
{
    /// <summary>Modelo de descriptor del front (@vladmandic/human, modelo faceres). Si cambia, los registros anteriores deben rehacerse.</summary>
    public const string Modelo = "human-faceres-3.3.6";

    public const string VersionAviso = "2026-11-17";

    public const string TextoAviso =
        "Autorizo expresamente a la empresa a tratar mis datos biométricos faciales: un patrón numérico calculado a partir de mi rostro y una foto de referencia. " +
        "La única finalidad es confirmar mi identidad cuando registro mi asistencia en WOW! Time. " +
        "La foto de referencia solo la ve Recursos Humanos para aprobar el registro. " +
        "Los datos se guardan en los servidores de la empresa, no se comparten con terceros y se eliminan cuando retiro mi consentimiento o cuando termina mi relación laboral. " +
        "Puedo retirar este consentimiento en cualquier momento desde mi Perfil; en ese caso registraré mi asistencia por otro medio que autorice Recursos Humanos.";

    /// <summary>Rechaza patrones vacíos, de tamaño inesperado o con valores no numéricos, y modelos distintos al vigente.</summary>
    public static void ValidarDescriptor(float[]? d, string? modelo)
    {
        if (modelo != Modelo) throw new ApiException(422, "rostro_modelo", "La app está desactualizada. Recarga la página e intenta de nuevo.");
        if (d is null || d.Length < 128 || d.Length > 2048 || d.Any(v => !float.IsFinite(v) || Math.Abs(v) > 100))
            throw ApiException.Validacion("El patrón facial no es válido. Intenta de nuevo.");
    }

    /// <summary>
    /// Similitud de 0 a 1 entre dos descriptores, con la misma fórmula que human.match.similarity
    /// (distancia euclidiana, multiplicador 25, normalizada al rango 0.2–0.8).
    /// </summary>
    public static double Similitud(float[] a, float[] b)
    {
        if (a.Length == 0 || a.Length != b.Length) return 0;
        double suma = 0;
        for (var i = 0; i < a.Length; i++) { var dif = (double)a[i] - b[i]; suma += dif * dif; }
        var dist = Math.Round(100 * 25 * suma, MidpointRounding.AwayFromZero) / 100;
        if (dist == 0) return 1;
        var norm = (1 - Math.Sqrt(dist) / 100 - 0.2) / (0.8 - 0.2);
        return Math.Round(100 * Math.Clamp(norm, 0, 1), MidpointRounding.AwayFromZero) / 100;
    }

    /// <summary>Borra el archivo de una foto y su registro.</summary>
    public async Task BorrarFoto(int archivoId)
    {
        var a = await db.Archivos.FindAsync(archivoId);
        if (a is null) return;
        try { File.Delete(almacen.RutaCompleta(a)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        db.Archivos.Remove(a);
    }

    /// <summary>Elimina el patrón y la foto de referencia (retiro del consentimiento, baja o decisión de RH).</summary>
    public async Task Eliminar(int colaboradorId, string motivo)
    {
        var r = await db.Rostros.FirstOrDefaultAsync(x => x.ColaboradorId == colaboradorId);
        if (r is null) return;
        if (r.FotoArchivoId is int f) await BorrarFoto(f);
        db.Rostros.Remove(r);
        bitacora.Registrar(colaboradorId, "seguridad", "Datos biométricos eliminados", motivo);
        await db.SaveChangesAsync();
    }
}
