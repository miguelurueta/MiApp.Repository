using System.Data;
using System.Text.RegularExpressions;
using MiApp.Models.Models.Radicacion.Radicados.Autocomplete;
using MiApp.Models.Models.Radicacion.ResolucionDocumental;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;
namespace MiApp.Repository.Repositorio.Radicador.Radicados.Autocomplete;

/// <summary>Busca sólo en la tabla seleccionada y contrasta identidad/contexto mediante consultas de lote.</summary>
public sealed class BusquedaRadicadosRepository : IBusquedaRadicadosRepository
{
    private readonly IDapperCrudEngine _motor;
    private readonly IDbConnectionFactory _fabrica;
    private static readonly Regex Identificador = new("^[A-Za-z_][A-Za-z0-9_]{0,99}$", RegexOptions.CultureInvariant);

    /// <summary>Compone el motor existente con recursos propios cuya liberación conserva la causa principal.</summary>
    /// <param name="motor">Motor SQL/QueryOptions existente, sin activar auditoría de contenido.</param>
    /// <param name="fabrica">Fábrica de conexiones por alias autenticado.</param>
    public BusquedaRadicadosRepository(IDapperCrudEngine motor, IDbConnectionFactory fabrica)
    { _motor = motor; _fabrica = fabrica; }

    /// <summary>Consulta un lote de límite más uno, sin escrituras ni consultas de red por sugerencia.</summary>
    /// <param name="criterios">Selección acreditada y búsqueda literal normalizada.</param>
    /// <param name="aliasDa">Alias autenticado; no procede del request JSON.</param>
    /// <param name="diagnostico">Causa principal y fallos secundarios, sin serializar.</param>
    /// <param name="cancellationToken">Cancelación comprobada antes y después de cada lectura heredada.</param>
    /// <returns>Lote ordenado o motivo interno de rechazo/fallo; cancelación se propaga.</returns>
    public async Task<ResultadoBusquedaRadicados> ConsultarCoincidenciasRadicadosAsync(CriteriosBusquedaRadicados criterios,
        string aliasDa, DatabaseOperationDiagnostics diagnostico, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(criterios);
        ArgumentNullException.ThrowIfNull(diagnostico);
        IDbConnection? conexion = null;
        var resultado = new ResultadoBusquedaRadicados { Motivo = MotivoResolucionDocumental.FalloConsulta };
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var tabla = criterios.Plantilla.Tabla;
            var proveedor = _fabrica.ProviderBsd().ToLowerInvariant();
            if (!Identificador.IsMatch(tabla) || proveedor is not ("mysql" or "postgresql" or "sqlserver"))
                return new() { Motivo = MotivoResolucionDocumental.EsquemaIncompatible };
            if (criterios.Plantilla.IdPlantilla <= 0 || criterios.LimiteResultados is < 1 or > 20
                || criterios.TextoConsecutivo.Length is < 2 or > 60)
                return new() { Motivo = MotivoResolucionDocumental.EntradaInvalida };
            if (!_fabrica.GetAvailableAliases().Contains(aliasDa, StringComparer.OrdinalIgnoreCase))
                return new() { Motivo = MotivoResolucionDocumental.ContextoInvalido };
            conexion = await _fabrica.GetOpenConnectionAsync(aliasDa);
            var esquema = proveedor == "mysql" ? "DATABASE()" : proveedor == "postgresql" ? "current_schema()" : "SCHEMA_NAME()";
            var columnas = await ConsultarLoteDocumentalAsync<ColumnaFuenteRadicados>(new QueryOptions {
                TableName = "INFORMATION_SCHEMA.COLUMNS", RawSelect = "TABLE_NAME AS Tabla, COLUMN_NAME AS Columna",
                SubQuery = $"WHERE TABLE_SCHEMA = {esquema} AND TABLE_NAME IN (@tabla, @indice)",
                RawParameters = new() { ["tabla"] = tabla, ["indice"] = "ra_registro_general_radicacion" }, DefaultAlias = aliasDa
            }, conexion, diagnostico, cancellationToken);
            var requeridas = new[] { "id_Radicado", "System_Plantilla_Radicado_id_Plantilla", "Consecutivo_Rad", "Asunto", "Remitente_Cor", "Fecha_Radicado" };
            var indice = new[] { "System_Plantilla_Radicado_id_Plantilla", "id_Radicado_plantilla", "Consecutivo_Rad", "Nombre_plantilla_radicado" };
            if (!requeridas.All(c => columnas.Any(x => string.Equals(x.Tabla, tabla, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Columna, c, StringComparison.OrdinalIgnoreCase)))
                || !indice.All(c => columnas.Any(x => x.Tabla.Equals("ra_registro_general_radicacion", StringComparison.OrdinalIgnoreCase) && x.Columna.Equals(c, StringComparison.OrdinalIgnoreCase))))
                resultado = new() { Motivo = MotivoResolucionDocumental.EsquemaIncompatible };
            else
            {
                var identificador = DelimitarTablaRadicados(tabla, proveedor);
                var tablaIndice = DelimitarTablaRadicados("ra_registro_general_radicacion", proveedor);
                var filas = await ConsultarLoteDocumentalAsync<SugerenciaDocumentalRadicado>(new QueryOptions {
                    TableName = identificador + " AS r",
                    RawSelect = "r.id_Radicado AS IdDocumento, r.System_Plantilla_Radicado_id_Plantilla AS IdPlantilla, " +
                        "r.Consecutivo_Rad AS ConsecutivoRadicado, r.Asunto AS AsuntoDocumental, r.Remitente_Cor AS RemitenteDocumental, r.Fecha_Radicado AS FechaRadicacion, " +
                        $"(SELECT COUNT(*) FROM {identificador} d WHERE d.System_Plantilla_Radicado_id_Plantilla = @plantilla AND d.Consecutivo_Rad = r.Consecutivo_Rad) AS CantidadIdentidades, " +
                        $"(SELECT COUNT(*) FROM {tablaIndice} g WHERE g.System_Plantilla_Radicado_id_Plantilla = @plantilla AND g.Consecutivo_Rad = r.Consecutivo_Rad) AS CantidadReferencias, " +
                        $"(SELECT COUNT(*) FROM {tablaIndice} g WHERE g.System_Plantilla_Radicado_id_Plantilla = @plantilla AND g.Consecutivo_Rad = r.Consecutivo_Rad AND g.id_Radicado_plantilla = r.id_Radicado AND g.Nombre_plantilla_radicado = @tabla) AS ReferenciasConcordantes",
                    SubQuery = "WHERE r.System_Plantilla_Radicado_id_Plantilla = @plantilla AND r.Consecutivo_Rad LIKE @patron ESCAPE '!'",
                    RawParameters = new() { ["plantilla"] = criterios.Plantilla.IdPlantilla, ["tabla"] = tabla,
                        ["patron"] = ConstruirPatronLiteralConsecutivo(criterios.TextoConsecutivo) },
                    OrderByFields = [new() { Column = "r.Consecutivo_Rad" }, new() { Column = "r.System_Plantilla_Radicado_id_Plantilla" }, new() { Column = "r.id_Radicado" }],
                    Limit = criterios.LimiteResultados + 1, DefaultAlias = aliasDa, EnableAudit = false
                }, conexion, diagnostico, cancellationToken);
                resultado = filas.Any(f => f.IdPlantilla != criterios.Plantilla.IdPlantilla || f.IdDocumento is <= 0 or > 9007199254740991
                    || string.IsNullOrWhiteSpace(f.ConsecutivoRadicado) || f.ConsecutivoRadicado.Length > 60
                    || f.CantidadIdentidades != 1 || f.CantidadReferencias != 1 || f.ReferenciasConcordantes != 1)
                    ? new() { Motivo = MotivoResolucionDocumental.IdentidadInconsistente }
                    : new() { Coincidencias = filas };
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (DatabaseOperationDiagnosticException fallo)
        {
            if (!ReferenceEquals(fallo.Diagnostic, diagnostico))
            {
                diagnostico.Capture(fallo.Diagnostic.Operation, fallo.Diagnostic.Cause);
                foreach (var secundaria in fallo.Diagnostic.Secondary)
                    diagnostico.CaptureSecondary(secundaria.Operation, secundaria.Cause);
            }
            resultado = new() { Motivo = MotivoResolucionDocumental.FalloConsulta };
        }
        catch (Exception causa) { diagnostico.Capture("consultar-sugerencias-radicados", causa); }
        finally
        {
            try { conexion?.Dispose(); }
            catch (Exception secundaria)
            {
                if (resultado.Motivo != MotivoResolucionDocumental.Ninguno && !diagnostico.Failed)
                    diagnostico.Capture("rechazo-lote-sugerencias-radicados", null);
                diagnostico.CaptureSecondary("liberar-lectura-sugerencias-radicados", secundaria);
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        return diagnostico.Failed && resultado.Motivo == MotivoResolucionDocumental.Ninguno
            ? new() { Motivo = MotivoResolucionDocumental.FalloConsulta } : resultado;
    }

    /// <summary>Delimita exclusivamente un nombre previamente validado de tabla por el proveedor reconocido.</summary>
    /// <param name="tabla">Identificador de configuración que cumple la lista permitida.</param>
    /// <param name="proveedor">Proveedor acreditado por la fábrica.</param>
    /// <returns>Identificador delimitado sin entrada SQL del cliente.</returns>
    private static string DelimitarTablaRadicados(string tabla, string proveedor)
        => proveedor == "mysql" ? "`" + tabla + "`" : proveedor == "sqlserver" ? "[" + tabla + "]" : "\"" + tabla + "\"";

    /// <summary>Construye contiene literal escapando primero el escape y después los comodines.</summary>
    /// <param name="texto">Fragmento normalizado del consecutivo, sin conversión numérica.</param>
    /// <returns>Patrón parametrizado para LIKE con ESCAPE '!'.</returns>
    private static string ConstruirPatronLiteralConsecutivo(string texto)
        => "%" + texto.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_").Replace("[", "![") + "%";

    /// <summary>Lee con el motor existente sobre conexión propia sin iniciar transacción ni transferir su propiedad.</summary>
    /// <typeparam name="T">Proyección interna de metadata o documento.</typeparam>
    /// <param name="opciones">QueryOptions controladas por el backend.</param>
    /// <param name="conexion">Recurso propio compartido por las lecturas del lote.</param>
    /// <param name="diagnostico">Captura principal, incluso resultado fallido sin excepción.</param>
    /// <param name="cancellationToken">Cancelación entre llamadas al motor heredado sin token.</param>
    /// <returns>Filas del lote; falla con diagnóstico interno sin serializar SQL.</returns>
    private async Task<IReadOnlyList<T>> ConsultarLoteDocumentalAsync<T>(QueryOptions opciones, IDbConnection conexion,
        DatabaseOperationDiagnostics diagnostico, CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Esta sobrecarga acepta la conexión del llamador y transacción nula: no se ejecuta BEGIN.
        // GetAllAsync libera internamente y podría sustituir la causa por un fallo de Dispose.
        var resultado = await _motor.GetAllBeginTransAsync<T>(opciones, conexion, null!, false);
        cancellationToken.ThrowIfCancellationRequested();
        if (resultado is null || !resultado.Success)
        {
            diagnostico.Capture("leer-lote-sugerencias-radicados", resultado?.Cause);
            throw new DatabaseOperationDiagnosticException(diagnostico);
        }
        return resultado.Data.ToArray();
    }

    /// <summary>Nombre de columna acreditado por catálogo del proveedor, nunca enviado al contrato público.</summary>
    private sealed class ColumnaFuenteRadicados
    {
        public string Tabla { get; set; } = string.Empty;
        public string Columna { get; set; } = string.Empty;
    }
}
