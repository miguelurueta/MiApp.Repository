using MiApp.Models.Models.DocumentProcessing.Office;
using System.Text.RegularExpressions;
using MiApp.Models.Models.DocumentProcessing.Ocr;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

/// <summary>Lee intenciones para administración sin conceder permiso de lectura del contenido documental.</summary>
public interface IStorageProcessingAdministrativeReadRepository
{
    /// <summary>Consulta una página de intenciones del gabinete y ámbito indicados por el servidor.</summary>
    /// <param name="scope">Ámbito acreditado de base.</param>
    /// <param name="cabinet">Gabinete canónico previamente autorizado para administración.</param>
    /// <param name="documentId">Identificador documental opcional.</param>
    /// <param name="status">Estado de intención opcional del catálogo vigente.</param>
    /// <param name="page">Página desde uno.</param>
    /// <param name="pageSize">Tamaño de página entre uno y cien.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Página interna y total acotados al mismo filtro de ámbito; el servicio elimina campos privados.</returns>
    Task<StorageProcessingIntentPage> ConsultarIntencionesAsync(StorageProcessingScope scope, string cabinet, long? documentId,
        string? status, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Busca intención por ID dentro de la base autenticada.</summary>
    /// <param name="scope">Ámbito acreditado.</param>
    /// <param name="intentId">Identificador positivo de intención.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Registro del ámbito o null; no autoriza contenido ni devuelve DTO HTTP.</returns>
    Task<StorageProcessingIntent?> ConsultarIntencionAsync(StorageProcessingScope scope, long intentId, CancellationToken cancellationToken = default);
    /// <summary>Consulta por clave exacta un perfil de la base sin aplicar selección por extensión de archivo.</summary>
    /// <param name="scope">Ámbito acreditado.</param>
    /// <param name="profileKey">Clave configurada por el administrador.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Perfil interno o null; no se serializan sus opciones técnicas a HTTP.</returns>
    Task<OcrProfileConfig?> ConsultarPerfilConfiguradoAsync(StorageProcessingScope scope, string profileKey, CancellationToken cancellationToken = default);

    /// <summary>Consulta el motor interno asociado al perfil sin publicar configuración ejecutable.</summary>
    /// <param name="scope">Ámbito acreditado.</param>
    /// <param name="engineId">Identificador derivado del perfil interno.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Motor interno o null, preservando la causa de los fallos de datos.</returns>
    Task<OcrEngineConfig?> ConsultarMotorConfiguradoAsync(StorageProcessingScope scope, long engineId, CancellationToken cancellationToken = default);

    /// <summary>Consulta perfil Office por clave exacta, sin sustituirlo por un perfil OCR.</summary>
    /// <param name="scope">Ámbito acreditado del servidor.</param>
    /// <param name="profileKey">Clave pública opaca de perfil Office.</param>
    /// <param name="cancellationToken">Cancelación de lectura.</param>
    /// <returns>Configuración Office o null; conserva causa de persistencia.</returns>
    Task<OfficeProfileConfig?> ConsultarPerfilOfficeConfiguradoAsync(StorageProcessingScope scope, string profileKey, CancellationToken cancellationToken = default);

    /// <summary>Consulta el motor Office asociado sin publicar configuración ejecutable.</summary>
    /// <param name="scope">Ámbito acreditado.</param>
    /// <param name="engineId">Motor referenciado por el perfil Office.</param>
    /// <param name="cancellationToken">Cancelación de lectura.</param>
    /// <returns>Motor Office o null; no produce una respuesta HTTP.</returns>
    Task<OfficeEngineConfig?> ConsultarMotorOfficeConfiguradoAsync(StorageProcessingScope scope, long engineId, CancellationToken cancellationToken = default);
}

/// <summary>Usa consultas parametrizadas del store existente para lecturas administrativas.</summary>
/// <param name="store">Persistencia transaccional Dapper con propagación de causa.</param>
public sealed class StorageProcessingAdministrativeReadRepository(StorageProcessingStore store) : IStorageProcessingAdministrativeReadRepository
{
    /// <summary>Proyección privada del agregado COUNT; el filtro de ámbito se especifica también en este tipo sin ScopeKey.</summary>
    private sealed class TotalIntenciones { public long Value { get; init; } }

    /// <summary>Consulta total y página con gabinete, ámbito y filtros parametrizados.</summary>
    /// <param name="scope">Base y ámbito resueltos por el servidor.</param>
    /// <param name="cabinet">Gabinete canónico administrativo.</param>
    /// <param name="documentId">Documento opcional dentro del gabinete.</param>
    /// <param name="status">Estado permitido opcional.</param>
    /// <param name="page">Número positivo de página.</param>
    /// <param name="pageSize">Tamaño entre uno y cien.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Registros internos y total del filtro; causas de DB se preservan mediante el store.</returns>
    public Task<StorageProcessingIntentPage> ConsultarIntencionesAsync(StorageProcessingScope scope, string cabinet, long? documentId,
        string? status, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var offset = ((long)page - 1) * pageSize;
        if (page <= 0 || pageSize is < 1 or > 100 || offset > int.MaxValue
            || !Regex.IsMatch(cabinet ?? "", @"\A[A-Za-z0-9_]{1,80}\z")
            || documentId is <= 0 || status is not null && !StorageProcessingIntentStateMachine.States.Contains(status))
            throw new StorageProcessingException("STORAGE_PROCESSING_PAGE_INVALID");
        return store.Transaction(scope, async session =>
        {
            var filters = new Dictionary<string, object> { ["scope_key"] = scope.ScopeKey, ["cabinet"] = cabinet! };
            if (documentId.HasValue) filters["document_id"] = documentId.Value;
            if (status is not null) filters["status"] = status;
            var total = (await session.Rows<TotalIntenciones>("intent", filters, limit: 1, select: "COUNT(*) AS Value")).Single().Value;
            var items = await session.Rows<StorageProcessingIntent>("intent", filters, limit: pageSize, descending: true, offset: (int)offset);
            return new StorageProcessingIntentPage { Items = items, Total = total, Page = page, PageSize = pageSize };
        }, cancellationToken);
    }

    /// <summary>Resuelve intención administrativa sin aceptar ámbito del cliente.</summary>
    /// <param name="scope">Base y ámbito acreditados.</param>
    /// <param name="intentId">ID positivo de intención.</param>
    /// <param name="cancellationToken">Cancelación de la consulta.</param>
    /// <returns>Registro visible por ámbito o null.</returns>
    public Task<StorageProcessingIntent?> ConsultarIntencionAsync(StorageProcessingScope scope, long intentId, CancellationToken cancellationToken = default)
    {
        if (intentId <= 0) throw new StorageProcessingException("STORAGE_PROCESSING_INTENT_INVALID");
        return store.Transaction(scope, async session =>
            (await session.Rows<StorageProcessingIntent>("intent", new() { ["id"] = intentId }, limit: 1)).SingleOrDefault(), cancellationToken);
    }
    /// <summary>Consulta por clave exacta un perfil de la base sin aplicar selección por extensión de archivo.</summary>
    /// <param name="scope">Ámbito acreditado.</param>
    /// <param name="profileKey">Clave configurada por el administrador.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Perfil interno o null; no se serializan sus opciones técnicas a HTTP.</returns>
    public Task<OcrProfileConfig?> ConsultarPerfilConfiguradoAsync(StorageProcessingScope scope, string profileKey, CancellationToken cancellationToken = default)
    {
        StorageProcessingCanonicalIdentity.Required(profileKey, 80);
        return store.Transaction(scope, async session => (await session.Rows<OcrProfileConfig>("ra_ocr_profile_config", new() { ["profile_key"] = profileKey }, limit: 1)).SingleOrDefault(), cancellationToken);
    }

    /// <summary>Consulta el motor interno asociado al perfil sin publicar configuración ejecutable.</summary>
    /// <param name="scope">Ámbito acreditado.</param>
    /// <param name="engineId">Identificador derivado del perfil interno.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Motor interno o null, preservando la causa de los fallos de datos.</returns>
    public Task<OcrEngineConfig?> ConsultarMotorConfiguradoAsync(StorageProcessingScope scope, long engineId, CancellationToken cancellationToken = default)
    {
        if (engineId <= 0) throw new StorageProcessingException("STORAGE_PROCESSING_PROFILE_INVALID");
        return store.Transaction(scope, async session => (await session.Rows<OcrEngineConfig>("ra_ocr_engine_config", new() { ["id"] = engineId }, limit: 1)).SingleOrDefault(), cancellationToken);
    }


    /// <summary>Lee el perfil Office exacto dentro de una sesión Dapper del ámbito.</summary>
    /// <param name="scope">Ámbito acreditado.</param>
    /// <param name="profileKey">Clave validada de perfil.</param>
    /// <param name="cancellationToken">Cancelación de la sesión.</param>
    /// <returns>Perfil configurado o null sin consultar otro catálogo.</returns>
    public Task<OfficeProfileConfig?> ConsultarPerfilOfficeConfiguradoAsync(StorageProcessingScope scope, string profileKey, CancellationToken cancellationToken = default)
    {
        StorageProcessingCanonicalIdentity.Required(profileKey, 80);
        return store.Transaction(scope, async session => (await session.Rows<OfficeProfileConfig>("ra_office_profile_config", new() { ["profile_key"] = profileKey }, limit: 1)).SingleOrDefault(), cancellationToken);
    }

    /// <summary>Lee el motor Office exacto manteniendo la cadena interna de persistencia.</summary>
    /// <param name="scope">Ámbito acreditado.</param>
    /// <param name="engineId">Identificador positivo de motor.</param>
    /// <param name="cancellationToken">Cancelación de la sesión.</param>
    /// <returns>Motor configurado o null.</returns>
    public Task<OfficeEngineConfig?> ConsultarMotorOfficeConfiguradoAsync(StorageProcessingScope scope, long engineId, CancellationToken cancellationToken = default)
    {
        if (engineId <= 0) throw new StorageProcessingException("STORAGE_PROCESSING_PROFILE_INVALID");
        return store.Transaction(scope, async session => (await session.Rows<OfficeEngineConfig>("ra_office_engine_config", new() { ["id"] = engineId }, limit: 1)).SingleOrDefault(), cancellationToken);
    }
}
