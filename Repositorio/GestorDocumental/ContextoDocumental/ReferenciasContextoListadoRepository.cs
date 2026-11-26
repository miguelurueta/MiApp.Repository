using System.Globalization;
using System.Text.RegularExpressions;
using MiApp.Models.Models.GestorDocumental.ContextoDocumental;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.ContextoDocumental;

public interface IReferenciasContextoListadoRepository
{
    /// <summary>Consulta referencias únicas del registro de Producción y su contexto de expediente.</summary>
    /// <param name="referencia">Registro y redundancias técnicas, sin autoridad del cliente.</param>
    /// <param name="alias">Alias documental autenticado.</param>
    /// <param name="cancelacion">Cancelación de las lecturas.</param>
    /// <returns>Contexto único, ausencia, ambigüedad o configuración incoherente; los fallos conservan causa interna.</returns>
    Task<ContextoDocumentalQueryResult> ResolverReferenciaProduccionAsync(ReferenciaOrigenDocumental referencia, string alias, CancellationToken cancelacion);
    /// <summary>Contrasta una identidad documental con el gabinete registrado y su fila real.</summary>
    /// <param name="referencia">Gabinete y documento seleccionados.</param>
    /// <param name="alias">Alias documental autenticado.</param>
    /// <param name="cancelacion">Cancelación de las lecturas.</param>
    /// <returns>Contexto único o rechazo técnico, sin evaluación de permisos de acciones.</returns>
    Task<ContextoDocumentalQueryResult> ResolverReferenciaDocuarchiAsync(ReferenciaOrigenDocumental referencia, string alias, CancellationToken cancelacion);
    /// <summary>Resuelve el documento actual asociado al registro persistido de Migración.</summary>
    /// <param name="referencia">Registro de Migración y redundancias técnicas.</param>
    /// <param name="alias">Alias documental autenticado.</param>
    /// <param name="cancelacion">Cancelación de las lecturas.</param>
    /// <returns>Contexto único o rechazo técnico; no interpreta limpieza de origen como eliminación documental.</returns>
    Task<ContextoDocumentalQueryResult> ResolverReferenciaMigracionAsync(ReferenciaOrigenDocumental referencia, string alias, CancellationToken cancelacion);
}

/// <summary>Lee referencias del listado mediante el motor existente, sin escrituras o políticas de módulos.</summary>
/// <param name="motor">Motor parametrizado de lectura.</param>
public sealed class ReferenciasContextoListadoRepository(IDapperCrudEngine motor) : IReferenciasContextoListadoRepository
{
    /// <summary>Recupera hasta dos candidatos para detectar la clave compuesta de Producción.</summary>
    /// <param name="referencia">Registro y referencias redundantes opcionales a contrastar.</param>
    /// <param name="alias">Alias documental autenticado.</param>
    /// <param name="cancelacion">Cancelación de las lecturas.</param>
    /// <returns>Contexto técnico; no comprueba reglas de expediente o niveles del módulo de Producción.</returns>
    public async Task<ContextoDocumentalQueryResult> ResolverReferenciaProduccionAsync(ReferenciaOrigenDocumental referencia, string alias, CancellationToken cancelacion)
    {
        var filtros = new Dictionary<string, object>
        {
            ["ID_REGISTRO_PRODUCION_DOCUMENTAL"] = ulong.Parse(referencia.IdRegistroProduccionDocumental!, CultureInfo.InvariantCulture)
        };
        if (!string.IsNullOrWhiteSpace(referencia.NombreGabinete)) filtros["NOMBRE_GABINETE"] = referencia.NombreGabinete.Trim();
        if (referencia.IdDocumento.HasValue) filtros["ID_DOCUMENTO_DOCUARCHI_ALMACEN"] = referencia.IdDocumento.Value;
        if (referencia.IdExpediente.HasValue) filtros["EXPEDIENTE_ARCHIVO_ID_EXPEDIENTE"] = referencia.IdExpediente.Value;
        var filas = await ConsultarReferenciasAsync<ReferenciaPersistidaListado>(new QueryOptions
        {
            TableName = "registro_producion_documental", DefaultAlias = alias, Filters = filtros, Limit = 2,
            RawSelect = "CAST(ID_REGISTRO_PRODUCION_DOCUMENTAL AS CHAR) AS IdRegistro, NOMBRE_GABINETE AS NombreGabinete, ID_DOCUMENTO_DOCUARCHI_ALMACEN AS IdDocumento, EXPEDIENTE_ARCHIVO_ID_EXPEDIENTE AS IdExpediente"
        }, cancelacion).ConfigureAwait(false);
        if (filas.Length != 1) return new(filas.Length == 0 ? ContextoDocumentalQueryStatus.NotFound : ContextoDocumentalQueryStatus.Ambiguous, []);
        return await ContrastarDocumentoPersistidoAsync(new(filas[0].NombreGabinete, filas[0].IdDocumento,
            IdRegistroProduccionDocumental: filas[0].IdRegistro, IdExpediente: filas[0].IdExpediente), alias, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Comprueba gabinete y documento, manteniendo el mismo ID limitado a su gabinete.</summary>
    /// <param name="referencia">Gabinete y documento previamente validados por forma.</param>
    /// <param name="alias">Alias documental autenticado.</param>
    /// <param name="cancelacion">Cancelación de las lecturas.</param>
    /// <returns>Contexto persistido o rechazo técnico.</returns>
    public Task<ContextoDocumentalQueryResult> ResolverReferenciaDocuarchiAsync(ReferenciaOrigenDocumental referencia, string alias, CancellationToken cancelacion) =>
        ContrastarDocumentoPersistidoAsync(referencia, alias, cancelacion);

    /// <summary>Contrasta la referencia de Migración con system1 sin confiar en nombres contradictorios.</summary>
    /// <param name="referencia">Registro y redundancias de gabinete/documento.</param>
    /// <param name="alias">Alias documental autenticado.</param>
    /// <param name="cancelacion">Cancelación de las lecturas.</param>
    /// <returns>Documento actual de ese origen, sin copiar archivos o restaurar versiones.</returns>
    public async Task<ContextoDocumentalQueryResult> ResolverReferenciaMigracionAsync(ReferenciaOrigenDocumental referencia, string alias, CancellationToken cancelacion)
    {
        var filas = await ConsultarReferenciasAsync<ReferenciaPersistidaListado>(new QueryOptions
        {
            TableName = "ra_mig_registro_migracion m", DefaultAlias = alias, Limit = 2,
            Joins = ["INNER JOIN system1 s ON s.id_gabinete = m.system1_id_gabinete"],
            RawSelect = "CAST(m.id_registro_migracion AS CHAR) AS IdRegistro, m.nombre_gabinete AS NombreGabinete, s.NOMBRE AS GabineteRegistrado, m.id_imagen AS IdDocumento",
            Filters = new() { ["m.id_registro_migracion"] = ulong.Parse(referencia.IdRegistroMigracion!, CultureInfo.InvariantCulture) }
        }, cancelacion).ConfigureAwait(false);
        if (filas.Length != 1) return new(filas.Length == 0 ? ContextoDocumentalQueryStatus.NotFound : ContextoDocumentalQueryStatus.Ambiguous, []);
        var fila = filas[0];
        if (!string.Equals(fila.NombreGabinete?.Trim(), fila.GabineteRegistrado?.Trim(), StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(referencia.NombreGabinete) && !string.Equals(referencia.NombreGabinete.Trim(), fila.GabineteRegistrado?.Trim(), StringComparison.OrdinalIgnoreCase)) ||
            (referencia.IdDocumento.HasValue && referencia.IdDocumento != fila.IdDocumento))
            return new(ContextoDocumentalQueryStatus.Ambiguous, []);
        return await ContrastarDocumentoPersistidoAsync(new(fila.GabineteRegistrado, fila.IdDocumento,
            IdRegistroMigracion: fila.IdRegistro), alias, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Verifica registro de gabinete, columnas e identidad real antes de fijar el alcance del listado.</summary>
    /// <param name="referencia">Referencias recuperadas o redundancias del origen.</param>
    /// <param name="alias">Alias documental autenticado.</param>
    /// <param name="cancelacion">Cancelación de las lecturas.</param>
    /// <returns>Candidato técnico sin propiedades de autorización o datos físicos del archivo.</returns>
    private async Task<ContextoDocumentalQueryResult> ContrastarDocumentoPersistidoAsync(ReferenciaOrigenDocumental referencia, string alias, CancellationToken cancelacion)
    {
        if (referencia.IdDocumento is null or <= 0 || string.IsNullOrWhiteSpace(referencia.NombreGabinete) ||
            !Regex.IsMatch(referencia.NombreGabinete.Trim(), "^[a-zA-Z0-9_]+$", RegexOptions.CultureInvariant))
            return new(ContextoDocumentalQueryStatus.InvalidConfiguration, []);
        var gabinetes = await ConsultarReferenciasAsync<ReferenciaPersistidaListado>(new QueryOptions
        {
            TableName = "system1", DefaultAlias = alias, RawSelect = "NOMBRE AS NombreGabinete",
            Filters = new() { ["NOMBRE"] = referencia.NombreGabinete.Trim() }, Limit = 2
        }, cancelacion).ConfigureAwait(false);
        if (gabinetes.Length != 1 || string.IsNullOrWhiteSpace(gabinetes[0].NombreGabinete))
            return new(gabinetes.Length == 0 ? ContextoDocumentalQueryStatus.NotFound : ContextoDocumentalQueryStatus.InvalidConfiguration, []);
        var gabinete = gabinetes[0].NombreGabinete!.Trim();
        if (!Regex.IsMatch(gabinete, "^[a-zA-Z0-9_]+$", RegexOptions.CultureInvariant)) return new(ContextoDocumentalQueryStatus.InvalidConfiguration, []);
        var columnas = await ConsultarReferenciasAsync<CampoGabineteListado>(new QueryOptions
        {
            TableName = "information_schema.COLUMNS", DefaultAlias = alias, RawSelect = "COLUMN_NAME AS Nombre",
            Filters = new() { ["TABLE_NAME"] = gabinete }, RawConditions = ["AND TABLE_SCHEMA = DATABASE()"]
        }, cancelacion).ConfigureAwait(false);
        var campos = columnas.Select(x => x.Nombre?.ToUpperInvariant()).Where(x => x is not null).Cast<string>().Distinct().ToArray();
        if (!campos.Contains("ID", StringComparer.Ordinal)) return new(ContextoDocumentalQueryStatus.InvalidConfiguration, []);
        var documentos = await ConsultarReferenciasAsync<DocumentoIdentidadListado>(new QueryOptions
        {
            TableName = gabinete, DefaultAlias = alias, Columns = ["ID"],
            Filters = new() { ["ID"] = referencia.IdDocumento.Value }, Limit = 2
        }, cancelacion).ConfigureAwait(false);
        if (documentos.Length != 1) return new(documentos.Length == 0 ? ContextoDocumentalQueryStatus.NotFound : ContextoDocumentalQueryStatus.Ambiguous, []);
        if (documentos[0].ID != referencia.IdDocumento.Value) return new(ContextoDocumentalQueryStatus.InvalidConfiguration, []);
        return new(ContextoDocumentalQueryStatus.Ready, [new ContextoDocumentalCandidate
        {
            NombreGabinete = gabinete, CampoRadicado = string.Empty, BusinessKey = referencia.IdDocumento.Value.ToString(CultureInfo.InvariantCulture),
            ReferenciaOrigen = referencia with { NombreGabinete = gabinete, IdDocumento = documentos[0].ID }, CamposGabinete = campos
        }]);
    }

    /// <summary>Lee sin auditoría de escritura y propaga la causa original incluso en resultados fallidos sin excepción.</summary>
    /// <typeparam name="T">Proyección técnica de las columnas consultadas.</typeparam>
    /// <param name="opciones">Consulta parametrizada con alias acreditado.</param>
    /// <param name="cancelacion">Cancelación de las lecturas.</param>
    /// <returns>Filas persistidas; un fallo lanza el envoltorio diagnóstico existente con causa/código en memoria.</returns>
    private async Task<T[]> ConsultarReferenciasAsync<T>(QueryOptions opciones, CancellationToken cancelacion) where T : class
    {
        cancelacion.ThrowIfCancellationRequested();
        var resultado = await motor.GetAllAsync<T>(opciones).ConfigureAwait(false);
        cancelacion.ThrowIfCancellationRequested();
        if (resultado is null || !resultado.Success)
        {
            var diagnostico = new DatabaseOperationDiagnostics();
            diagnostico.Capture("context", resultado?.Cause);
            var fallo = new DatabaseOperationDiagnosticException(diagnostico);
            fallo.Data["CodigoResultadoListado"] = resultado?.ErrorCode ?? 0;
            throw fallo;
        }
        return resultado.Data?.ToArray() ?? [];
    }
}

/// <summary>Proyección interna de registro/gabinete/documento, sin permisos ni información de almacenamiento.</summary>
public sealed class ReferenciaPersistidaListado
{
    public string? IdRegistro { get; init; }
    public string? NombreGabinete { get; init; }
    public string? GabineteRegistrado { get; init; }
    public long? IdDocumento { get; init; }
    public int? IdExpediente { get; init; }
}
/// <summary>Proyección interna de una columna real del gabinete.</summary>
public sealed class CampoGabineteListado { public string? Nombre { get; init; } }
/// <summary>Proyección interna de la identidad del documento almacenado.</summary>
public sealed class DocumentoIdentidadListado { public long ID { get; init; } }
