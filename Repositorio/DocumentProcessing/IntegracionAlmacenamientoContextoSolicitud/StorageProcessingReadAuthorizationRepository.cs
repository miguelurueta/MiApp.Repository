using System.Text.RegularExpressions;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

/// <summary>Resuelve permiso de consulta de imagen persistido; no usa política OCR como autorización.</summary>
public interface IStorageProcessingReadAuthorizationRepository
{
    /// <summary>Comprueba metadatos de gabinete y permiso vigente con precedencia de grupo sobre usuario.</summary>
    /// <param name="alias">Alias acreditado por el servidor.</param>
    /// <param name="daUserId">Identidad DocuArchi del actor, no su ID administrativo.</param>
    /// <param name="cabinet">Gabinete seleccionado que se contrasta con metadatos.</param>
    /// <param name="cancellationToken">Cancelación de las lecturas.</param>
    /// <returns>Gabinete canónico permitido o null ante ausencia, denegación o ambigüedad.</returns>
    Task<string?> ConsultarGabineteVisibleAsync(string alias, long daUserId, string cabinet, CancellationToken cancellationToken = default);

    /// <summary>Comprueba permiso vigente y existencia documental dentro del gabinete acreditado.</summary>
    /// <param name="daUserId">Actor DocuArchi acreditado.</param>
    /// <param name="cabinet">Gabinete seleccionado.</param>
    /// <param name="documentId">Identificador público positivo del documento.</param>
    /// <param name="alias">Alias del servidor.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>True únicamente con permiso persistido y documento existente; no certifica ACL de otro módulo.</returns>
    Task<bool> PuedeLeerDocumentoAsync(long daUserId, string cabinet, long documentId, string alias, CancellationToken cancellationToken = default);
}

/// <summary>Centraliza el comportamiento de permisos de gabinete previamente usado por AgentContext, sin depender de ese módulo.</summary>
/// <param name="engine">Motor Dapper parametrizado existente.</param>
/// <param name="connections">Catálogo de alias configurados en servidor.</param>
public sealed class StorageProcessingReadAuthorizationRepository(IDapperCrudEngine engine, IDbConnectionFactory connections) : IStorageProcessingReadAuthorizationRepository
{
    private sealed class GabineteAutorizable { public string Cabinet { get; init; } = ""; }
    private sealed class GrupoActor { public int GroupId { get; init; } }
    private sealed class PermisoLectura { public int Allowed { get; init; } }
    private sealed class DocumentoVisible { public long Id { get; init; } }

    /// <summary>Consulta permisos actuales sin cachear concesiones ni permitir SQL o alias arbitrarios.</summary>
    /// <param name="alias">Alias acreditado del servidor.</param>
    /// <param name="daUserId">Identidad DocuArchi.</param>
    /// <param name="cabinet">Gabinete que se contrasta con metadatos activos.</param>
    /// <param name="cancellationToken">Cancelación de las lecturas.</param>
    /// <returns>Nombre canónico permitido o null si no se acredita acceso.</returns>
    public async Task<string?> ConsultarGabineteVisibleAsync(string alias, long daUserId, string cabinet, CancellationToken cancellationToken = default)
    {
        if (daUserId <= 0 || !Regex.IsMatch(cabinet ?? "", @"\A[A-Za-z0-9_]{1,80}\z")) return null;
        var routes = await ConsultarFilasAsync<GabineteAutorizable>(new QueryOptions
        {
            TableName = "system1rut", DefaultAlias = alias, Columns = ["gabinete AS Cabinet"],
            Filters = new() { ["gabinete"] = cabinet!, ["tipo_rut"] = 1, ["est_rut"] = 1 }, Limit = 100
        }, cancellationToken);
        if (routes.Length == 0 || routes.Select(row => row.Cabinet).Distinct(StringComparer.Ordinal).Count() != 1
            || !Regex.IsMatch(routes[0].Cabinet, @"\A[A-Za-z0-9_]{1,80}\z")) return null;
        var groups = await ConsultarFilasAsync<GrupoActor>(new QueryOptions
        {
            TableName = "relacion_usu_grup", DefaultAlias = alias, Columns = ["GRUPOS_DA_Clave_Grupo AS GroupId"],
            Filters = new() { ["USUARIOS_DA_Clave_Usuario"] = daUserId }, Limit = 2
        }, cancellationToken);
        if (groups.Length > 1) return null;
        PermisoLectura? permission = null;
        if (groups.FirstOrDefault()?.GroupId is > 0)
        {
            var permissions = await ConsultarFilasAsync<PermisoLectura>(new QueryOptions
            {
                TableName = "permisos_grupos_gabinetes", DefaultAlias = alias, Columns = ["CONSULTA_IMAGEN AS Allowed"],
                Filters = new() { ["GRUPOS_DA_Clave_Grupo"] = groups[0].GroupId, ["NOMBRE_GABINETE"] = cabinet! }, Limit = 2
            }, cancellationToken);
            if (permissions.Length > 1) return null;
            permission = permissions.SingleOrDefault();
        }
        if (permission is null)
        {
            var permissions = await ConsultarFilasAsync<PermisoLectura>(new QueryOptions
            {
                TableName = "permisos_usuarios_gabinetes", DefaultAlias = alias, Columns = ["CONSULTA_IMAGEN AS Allowed"],
                Filters = new() { ["USUARIOS_DA_Clave_Usuario"] = daUserId, ["NOMBRE_GABINETE"] = cabinet! }, Limit = 2
            }, cancellationToken);
            if (permissions.Length > 1) return null;
            permission = permissions.SingleOrDefault();
        }
        return permission?.Allowed == 1 ? routes[0].Cabinet : null;
    }

    /// <summary>Revalida permiso persistido antes de consultar existencia en la tabla acreditada por metadatos.</summary>
    /// <param name="daUserId">Identidad DocuArchi autenticada.</param>
    /// <param name="cabinet">Gabinete seleccionado.</param>
    /// <param name="documentId">Documento dentro del gabinete.</param>
    /// <param name="alias">Alias acreditado del servidor.</param>
    /// <param name="cancellationToken">Cancelación de las lecturas.</param>
    /// <returns>Permiso de gabinete y existencia; no extiende permisos del módulo consumidor.</returns>
    public async Task<bool> PuedeLeerDocumentoAsync(long daUserId, string cabinet, long documentId, string alias, CancellationToken cancellationToken = default)
    {
        if (documentId <= 0) return false;
        var canonical = await ConsultarGabineteVisibleAsync(alias, daUserId, cabinet, cancellationToken);
        if (canonical is null) return false;
        return (await ConsultarFilasAsync<DocumentoVisible>(new QueryOptions
        {
            TableName = canonical, DefaultAlias = alias, Columns = ["ID AS Id"],
            Filters = new() { ["ID"] = documentId }, Limit = 1
        }, cancellationToken)).Length == 1;
    }

    /// <summary>Ejecuta lecturas parametrizadas preservando causa y rechazando alias fuera del catálogo del servidor.</summary>
    /// <typeparam name="T">Proyección interna de lectura.</typeparam>
    /// <param name="query">Consulta construida exclusivamente con identificadores de código o metadatos acreditados.</param>
    /// <param name="cancellationToken">Cancelación de las lecturas.</param>
    /// <returns>Filas disponibles; un fallo conserva la causa interna sin publicar SQL ni detalle crudo.</returns>
    private async Task<T[]> ConsultarFilasAsync<T>(QueryOptions query, CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!connections.GetAvailableAliases().Contains(query.DefaultAlias, StringComparer.OrdinalIgnoreCase)) throw new UnauthorizedAccessException();
        query.EnableAudit = false;
        var result = await engine.GetAllAsync<T>(query);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success) throw new StorageProcessingException("STORAGE_PROCESSING_AUTHORIZATION_FAILED", result.Cause);
        return result.Data.ToArray();
    }
}
