using System.Text.RegularExpressions;
using MiApp.DTOs.DTOs.Common;
using MiApp.DTOs.DTOs.GestorDocumental.TipologiasDocumentales;
using MiApp.Repository.DataAccess;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestorDocumental.TipologiasDocumentales
{
    public interface ISolicitaListaTipologiasDocumentalesRepository
    {
        Task<List<ResponseDropdownDto>> SolicitaPorProduccionExpedienteAsync(long idExpediente, string defaultDbAlias, string requestId);
        Task<List<ResponseDropdownDto>> SolicitaPorRadicacionTramiteAsync(long idTipoTramite, bool esEntrante, string defaultDbAlias, string requestId);
        Task<List<ResponseDropdownDto>> SolicitaPorWorkflowTramiteAsync(long idTipoTramite, bool esEntrante, string defaultDbAlias, string requestId);
        Task<List<ResponseDropdownDto>> SolicitaPorSerieAsync(long idSerie, string defaultDbAlias, string requestId);
        Task<List<ResponseDropdownDto>> SolicitaPorSubSerieAsync(long idSubSerie, string defaultDbAlias, string requestId);
        Task<List<TipologiaDocumentalDto>> SolicitaDetallePorTramiteAsync(long idTipoTramite, bool esEntrante, string defaultDbAlias, string requestId);
        Task<bool> SolicitaPoliticaGlobalAsync(long idTipoTramite, bool esEntrante, string defaultDbAlias, string requestId);
    }

    public interface IContextoTipologiaResolverRepository
    {
        Task<int?> SolicitaIdRutaWorkflowPorTareaAsync(long idTareaWf, string defaultDbAlias, string requestId);
        Task<string?> SolicitaNombreRutaWorkflowAsync(int idRutaWf, string defaultDbAlias, string requestId);
        Task<string?> SolicitaNombreCampoTramiteRutaAsync(int idRutaWf, string defaultDbAlias, string requestId);
        Task<string?> SolicitaNombreTramiteWorkflowAsync(long idTareaWf, string nombreRutaWorkflow, string nombreCampoTramite, string defaultDbAlias, string requestId);
        Task<long?> SolicitaIdTipoTramitePorDescripcionAsync(string nombreTramite, string defaultDbAlias, string requestId);
        Task<long?> SolicitaIdTipoTramiteExternoPorNombreAsync(string nombreTramite, string defaultDbAlias, string requestId);
        Task<long?> SolicitaIdExpedientePorRadicadoExternoAsync(string radicadoExterno, string defaultDbAlias, string requestId);
        Task<long?> SolicitaIdExpedienteSiiAsync(string matricula, string nombreGabinete, string defaultDbAlias, string requestId);
    }

    public sealed class SolicitaListaTipologiasDocumentalesRepository :
        ISolicitaListaTipologiasDocumentalesRepository,
        IContextoTipologiaResolverRepository
    {
        private readonly IDapperCrudEngine _engine;
        private readonly ILogger<SolicitaListaTipologiasDocumentalesRepository> _logger;

        public SolicitaListaTipologiasDocumentalesRepository(
            IDapperCrudEngine engine,
            ILogger<SolicitaListaTipologiasDocumentalesRepository> logger)
        {
            _engine = engine;
            _logger = logger;
        }

        public async Task<List<ResponseDropdownDto>> SolicitaPorProduccionExpedienteAsync(
            long idExpediente,
            string defaultDbAlias,
            string requestId)
        {
            var expediente = await ObtenerEstructuraExpedienteAsync(idExpediente, defaultDbAlias, requestId);
            if (expediente == null)
            {
                return [];
            }

            return expediente.CodigoSubSerie.HasValue && expediente.CodigoSubSerie.Value > 0
                ? await SolicitaPorSubSerieAsync(expediente.CodigoSubSerie.Value, defaultDbAlias, requestId)
                : await SolicitaPorSerieAsync(expediente.CodigoSerie, defaultDbAlias, requestId);
        }

        public Task<List<ResponseDropdownDto>> SolicitaPorRadicacionTramiteAsync(
            long idTipoTramite,
            bool esEntrante,
            string defaultDbAlias,
            string requestId)
        {
            return SolicitaPorTramiteAsync(idTipoTramite, esEntrante, defaultDbAlias, requestId, "RADICACION");
        }

        public Task<List<ResponseDropdownDto>> SolicitaPorWorkflowTramiteAsync(
            long idTipoTramite,
            bool esEntrante,
            string defaultDbAlias,
            string requestId)
        {
            return SolicitaPorTramiteAsync(idTipoTramite, esEntrante, defaultDbAlias, requestId, "WORKFLOW");
        }

        public async Task<List<TipologiaDocumentalDto>> SolicitaDetallePorTramiteAsync(
            long idTipoTramite,
            bool esEntrante,
            string defaultDbAlias,
            string requestId)
        {
            var filterColumn = esEntrante
                ? "rdt.tipo_doc_entrante_id_Tipo_Doc_Entrante"
                : "rdt.tipo_doc_saliente_id_Tip_Doc_Saliente";
            var options = new QueryOptions
            {
                TableName = "ra_dig_tipos_docum_lista_chequeo rdt",
                DefaultAlias = defaultDbAlias.Trim(),
                RawSelect = "tds.Id_Tipo_Doc_Series AS Id, tds.Descripcion_Documento AS Descripcion, rdt.OBLIGATORIO AS Obligatorio, rdt.UNICO AS Unico",
                Joins =
                [
                    "INNER JOIN tipo_doc_series tds ON tds.Id_Tipo_Doc_Series = rdt.tipo_doc_series_Id_Tipo_Doc_Series"
                ],
                Filters = new Dictionary<string, object> { [filterColumn] = idTipoTramite },
                OrderByFields =
                [
                    new OrderByField { Column = "tds.Descripcion_Documento", Direction = "ASC" }
                ]
            };

            var result = await _engine.GetAllAsync<TipologiaDocumentalDto>(options);
            EnsureSuccess(result, options.TableName);
            var rows = result.Data?.ToList() ?? [];
            _logger.LogInformation(
                "tipologias.rules.query requestId={RequestId} alias={Alias} idTipoTramite={IdTipoTramite} esEntrante={EsEntrante} rows={Rows}",
                requestId, defaultDbAlias, idTipoTramite, esEntrante, rows.Count);
            return rows;
        }

        public async Task<bool> SolicitaPoliticaGlobalAsync(
            long idTipoTramite,
            bool esEntrante,
            string defaultDbAlias,
            string requestId)
        {
            var filterColumn = esEntrante
                ? "tipo_doc_entrante_id_Tipo_Doc_Entrante"
                : "tipo_doc_saliente_id_Tip_Doc_Saliente";
            var options = new QueryOptions
            {
                TableName = "RA_DIG_CONFIG_DIGITALIZACION",
                DefaultAlias = defaultDbAlias.Trim(),
                RawSelect = "OBLIGA_LISTA_CHEQUEO AS RequiereTipologia",
                Filters = new Dictionary<string, object> { [filterColumn] = idTipoTramite },
                Limit = 1
            };

            var result = await _engine.GetAllAsync<ConfiguracionTipologiaGlobalRow>(options);
            EnsureSuccess(result, options.TableName);
            var requiere = result.Data?.FirstOrDefault()?.RequiereTipologia == 1;
            _logger.LogInformation(
                "tipologias.policy.query requestId={RequestId} alias={Alias} idTipoTramite={IdTipoTramite} esEntrante={EsEntrante} requiereTipologia={RequiereTipologia}",
                requestId, defaultDbAlias, idTipoTramite, esEntrante, requiere);
            return requiere;
        }

        public async Task<List<ResponseDropdownDto>> SolicitaPorSerieAsync(
            long idSerie,
            string defaultDbAlias,
            string requestId)
        {
            var options = new QueryOptions
            {
                TableName = "tipo_doc_series tds",
                DefaultAlias = defaultDbAlias.Trim(),
                RawSelect = "DISTINCT tds.Id_Tipo_Doc_Series AS Id, tds.Descripcion_Documento AS Descripcion",
                Filters = new Dictionary<string, object> { ["Series_Documentales_Id_Series"] = idSerie },
                RawConditions =
                [
                    "AND tds.Estado_Tipo = 1 AND tds.sub_serie_id_serie IS NULL OR tds.tipo_doc_trasversal = 1"
                ],
                OrderByFields =
                [
                    new OrderByField { Column = "tds.Descripcion_Documento", Direction = "ASC" }
                ]
            };

            return await ExecuteDropdownQueryAsync(options, defaultDbAlias, requestId, "TRD_SERIE");
        }

        public async Task<List<ResponseDropdownDto>> SolicitaPorSubSerieAsync(
            long idSubSerie,
            string defaultDbAlias,
            string requestId)
        {
            var options = new QueryOptions
            {
                TableName = "tipo_doc_series tds",
                DefaultAlias = defaultDbAlias.Trim(),
                RawSelect = "DISTINCT tds.Id_Tipo_Doc_Series AS Id, tds.Descripcion_Documento AS Descripcion",
                Filters = new Dictionary<string, object> { ["sub_serie_id_serie"] = idSubSerie },
                RawConditions =
                [
                    "AND tds.Estado_Tipo = 1 OR tds.tipo_doc_trasversal = 1"
                ],
                OrderByFields =
                [
                    new OrderByField { Column = "tds.Descripcion_Documento", Direction = "ASC" }
                ]
            };

            return await ExecuteDropdownQueryAsync(options, defaultDbAlias, requestId, "TRD_SUBSERIE");
        }

        public async Task<int?> SolicitaIdRutaWorkflowPorTareaAsync(long idTareaWf, string defaultDbAlias, string requestId)
        {
            var result = await _engine.GetAllAsync<RutaWorkflowTareaRow>(
                new QueryOptions
                {
                    TableName = "INICIO_TAREAS_WORKFLOW",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["Rutas_Workflow_id_Ruta AS IdRutaWf"],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_TAREA"] = idTareaWf
                    },
                    Limit = 1
                });

            EnsureSuccess(result, "INICIO_TAREAS_WORKFLOW");
            var idRutaWf = NormalizePositive(result.Data?.FirstOrDefault()?.IdRutaWf);

            _logger.LogInformation(
                "tipologias.context.resolve.workflow.route_from_task.result requestId={RequestId} alias={Alias} idTareaWf={IdTareaWf} idRutaWfResolved={IdRutaWfResolved} found={Found}",
                requestId,
                defaultDbAlias,
                idTareaWf,
                idRutaWf,
                idRutaWf.HasValue);

            return idRutaWf;
        }

        public async Task<string?> SolicitaNombreCampoTramiteRutaAsync(int idRutaWf, string defaultDbAlias, string requestId)
        {
            var result = await _engine.GetAllAsync<NombreCampoTramiteRutaRow>(
                new QueryOptions
                {
                    TableName = "configuracion_listado_ruta",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["Nombre_Campo AS NombreCampo"],
                    Filters = new Dictionary<string, object>
                    {
                        ["Rutas_Workflow_id_Ruta"] = idRutaWf,
                        ["campo_tramite"] = 1
                    },
                    Limit = 1
                });

            EnsureSuccess(result, "configuracion_listado_ruta");
            var nombreCampo = Normalize(result.Data?.FirstOrDefault()?.NombreCampo);
            if (!string.IsNullOrWhiteSpace(nombreCampo))
            {
                DynamicTableQueryOptions.ValidateIdentifier(nombreCampo, nameof(nombreCampo));
            }

            _logger.LogInformation(
                "tipologias.context.resolve.workflow.field requestId={RequestId} alias={Alias} idRutaWf={IdRutaWf} found={Found}",
                requestId,
                defaultDbAlias,
                idRutaWf,
                !string.IsNullOrWhiteSpace(nombreCampo));

            return nombreCampo;
        }

        public async Task<string?> SolicitaNombreRutaWorkflowAsync(int idRutaWf, string defaultDbAlias, string requestId)
        {
            var result = await _engine.GetAllAsync<NombreRutaWorkflowRow>(
                new QueryOptions
                {
                    TableName = "rutas_workflow",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["Nombre_Ruta AS NombreRutaWorkflow"],
                    Filters = new Dictionary<string, object>
                    {
                        ["id_Ruta"] = idRutaWf
                    },
                    Limit = 1
                });

            EnsureSuccess(result, "rutas_workflow");
            var nombreRutaWorkflow = Normalize(result.Data?.FirstOrDefault()?.NombreRutaWorkflow);
            if (!string.IsNullOrWhiteSpace(nombreRutaWorkflow))
            {
                DynamicTableQueryOptions.ValidateIdentifier(nombreRutaWorkflow, nameof(nombreRutaWorkflow));
            }

            _logger.LogInformation(
                "tipologias.context.resolve.workflow.route requestId={RequestId} alias={Alias} idRutaWf={IdRutaWf} found={Found}",
                requestId,
                defaultDbAlias,
                idRutaWf,
                !string.IsNullOrWhiteSpace(nombreRutaWorkflow));

            return nombreRutaWorkflow;
        }

        public async Task<string?> SolicitaNombreTramiteWorkflowAsync(
            long idTareaWf,
            string nombreRutaWorkflow,
            string nombreCampoTramite,
            string defaultDbAlias,
            string requestId)
        {
            var options = DynamicTableQueryOptions.ForWorkflowRoute(
                nombreRutaWorkflow,
                defaultDbAlias,
                $"{DynamicTableQueryOptions.ValidateIdentifier(nombreCampoTramite, nameof(nombreCampoTramite))} AS NombreTramite",
                new Dictionary<string, object>
                {
                    ["INICIO_TAREAS_WORKFLOW_ID_TAREA"] = idTareaWf
                });

            var result = await _engine.GetAllAsync<NombreTramiteWorkflowRow>(options);
            EnsureSuccess(result, options.TableName);
            var nombreTramite = Normalize(result.Data?.FirstOrDefault()?.NombreTramite);

            _logger.LogInformation(
                "tipologias.context.resolve.workflow.value requestId={RequestId} alias={Alias} idTareaWf={IdTareaWf} nombreRutaWorkflow={NombreRutaWorkflow} found={Found}",
                requestId,
                defaultDbAlias,
                idTareaWf,
                nombreRutaWorkflow,
                !string.IsNullOrWhiteSpace(nombreTramite));

            return nombreTramite;
        }

        public Task<long?> SolicitaIdTipoTramitePorDescripcionAsync(string nombreTramite, string defaultDbAlias, string requestId)
        {
            return SolicitaIdTipoTramiteAsync(
                new Dictionary<string, object> { ["Descripcion_Doc"] = nombreTramite.Trim() },
                defaultDbAlias,
                requestId,
                "tipo_doc_entrante.descripcion");
        }

        public Task<long?> SolicitaIdTipoTramiteExternoPorNombreAsync(string nombreTramite, string defaultDbAlias, string requestId)
        {
            return SolicitaIdTipoTramiteAsync(
                new Dictionary<string, object>
                {
                    ["nombre_tramite"] = nombreTramite.Trim(),
                    ["tipo_tramite"] = 2
                },
                defaultDbAlias,
                requestId,
                "tipo_doc_entrante.externo");
        }

        public async Task<long?> SolicitaIdExpedientePorRadicadoExternoAsync(string radicadoExterno, string defaultDbAlias, string requestId)
        {
            var result = await _engine.GetAllAsync<ExpedienteIdRow>(
                new QueryOptions
                {
                    TableName = "ra_relacion_radicado_externo_expediente",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["expediente_archivo_ID_EXPEDIENTE AS IdExpediente"],
                    Filters = new Dictionary<string, object> { ["RadicadoExterno"] = radicadoExterno.Trim() },
                    Limit = 1
                });

            EnsureSuccess(result, "ra_relacion_radicado_externo_expediente");
            return NormalizePositive(result.Data?.FirstOrDefault()?.IdExpediente);
        }

        public async Task<long?> SolicitaIdExpedienteSiiAsync(string matricula, string nombreGabinete, string defaultDbAlias, string requestId)
        {
            var result = await _engine.GetAllAsync<ExpedienteIdRow>(
                new QueryOptions
                {
                    TableName = "ra_sii_cache_exepediente",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["IdExpediente AS IdExpediente"],
                    Filters = new Dictionary<string, object>
                    {
                        ["Matricula"] = matricula.Trim(),
                        ["NombreGabinete"] = nombreGabinete.Trim()
                    },
                    Limit = 1
                });

            EnsureSuccess(result, "ra_sii_cache_exepediente");
            return NormalizePositive(result.Data?.FirstOrDefault()?.IdExpediente);
        }

        private async Task<List<ResponseDropdownDto>> SolicitaPorTramiteAsync(
            long idTipoTramite,
            bool esEntrante,
            string defaultDbAlias,
            string requestId,
            string contexto)
        {
            var filterColumn = esEntrante
                ? "tipo_doc_entrante_id_Tipo_Doc_Entrante"
                : "tipo_doc_saliente_id_Tip_Doc_Saliente";

            var options = new QueryOptions
            {
                TableName = "ra_dig_tipos_docum_lista_chequeo rdt",
                DefaultAlias = defaultDbAlias.Trim(),
                RawSelect = "DISTINCT tds.Id_Tipo_Doc_Series AS Id, tds.Descripcion_Documento AS Descripcion",
                Joins =
                [
                    "INNER JOIN tipo_doc_series tds ON tds.Id_Tipo_Doc_Series = rdt.tipo_doc_series_Id_Tipo_Doc_Series"
                ],
                Filters = new Dictionary<string, object> { [filterColumn] = idTipoTramite },
                OrderByFields =
                [
                    new OrderByField { Column = "tds.Descripcion_Documento", Direction = "ASC" }
                ]
            };

            return await ExecuteDropdownQueryAsync(options, defaultDbAlias, requestId, contexto);
        }

        private async Task<ExpedienteTrdRow?> ObtenerEstructuraExpedienteAsync(
            long idExpediente,
            string defaultDbAlias,
            string requestId)
        {
            var result = await _engine.GetAllAsync<ExpedienteTrdRow>(
                new QueryOptions
                {
                    TableName = "expediente_archivo",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "CODIGO_SERIE_TRD AS CodigoSerie",
                        "CODIGO_SUB_SERIE_TRD AS CodigoSubSerie"
                    ],
                    Filters = new Dictionary<string, object> { ["ID_EXPEDIENTE"] = idExpediente },
                    Limit = 1
                });

            EnsureSuccess(result, "expediente_archivo");
            var row = result.Data?.FirstOrDefault();

            _logger.LogInformation(
                "TipologiasDocumentales repository expediente query requestId={RequestId} contexto={Contexto} alias={Alias} found={Found}",
                requestId,
                "PRODUCCION",
                defaultDbAlias,
                row != null);

            return row;
        }

        private async Task<long?> SolicitaIdTipoTramiteAsync(
            Dictionary<string, object> filters,
            string defaultDbAlias,
            string requestId,
            string source)
        {
            var result = await _engine.GetAllAsync<TipoTramiteIdRow>(
                new QueryOptions
                {
                    TableName = "tipo_doc_entrante",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["id_Tipo_Doc_Entrante AS IdTipoTramite"],
                    Filters = filters,
                    Limit = 1
                });

            EnsureSuccess(result, source);
            var idTipoTramite = NormalizePositive(result.Data?.FirstOrDefault()?.IdTipoTramite);

            _logger.LogInformation(
                "tipologias.context.resolve.tramite.lookup requestId={RequestId} alias={Alias} source={Source} found={Found}",
                requestId,
                defaultDbAlias,
                source,
                idTipoTramite.HasValue);

            return idTipoTramite;
        }

        private async Task<List<ResponseDropdownDto>> ExecuteDropdownQueryAsync(
            QueryOptions options,
            string defaultDbAlias,
            string requestId,
            string contexto)
        {
            var result = await _engine.GetAllAsync<ResponseDropdownDto>(options);
            EnsureSuccess(result, options.TableName);
            var rows = result.Data?.ToList() ?? [];

            _logger.LogInformation(
                "TipologiasDocumentales repository query requestId={RequestId} contexto={Contexto} alias={Alias} rows={Rows}",
                requestId,
                contexto,
                defaultDbAlias,
                rows.Count);

            return rows;
        }

        private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static long? NormalizePositive(long? value) => value.HasValue && value.Value > 0 ? value.Value : null;

        private static int? NormalizePositive(int? value) => value.HasValue && value.Value > 0 ? value.Value : null;

        private static void EnsureSuccess<T>(QueryResult<T>? result, string source) where T : class
        {
            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? $"No fue posible consultar {source}");
            }
        }

        private sealed class ExpedienteTrdRow
        {
            public long CodigoSerie { get; init; }
            public long? CodigoSubSerie { get; init; }
        }

        private sealed class NombreCampoTramiteRutaRow { public string? NombreCampo { get; init; } }
        private sealed class NombreRutaWorkflowRow { public string? NombreRutaWorkflow { get; init; } }
        private sealed class NombreTramiteWorkflowRow { public string? NombreTramite { get; init; } }
        private sealed class TipoTramiteIdRow { public long? IdTipoTramite { get; init; } }
        private sealed class ExpedienteIdRow { public long? IdExpediente { get; init; } }
        public sealed class RutaWorkflowTareaRow { public int? IdRutaWf { get; init; } }
        public sealed class ConfiguracionTipologiaGlobalRow { public int RequiereTipologia { get; init; } }
    }

    public static class DynamicTableQueryOptions
    {
        private static readonly Regex SafeIdentifierRegex = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static QueryOptions ForWorkflowRoute(
            string nombreRutaWorkflow,
            string defaultDbAlias,
            string rawSelect,
            Dictionary<string, object> filters)
        {
            return new QueryOptions
            {
                TableName = $"dat_adic_tar{ValidateIdentifier(nombreRutaWorkflow, nameof(nombreRutaWorkflow))}",
                DefaultAlias = defaultDbAlias.Trim(),
                RawSelect = rawSelect,
                Filters = filters,
                Limit = 1
            };
        }

        public static string ValidateIdentifier(string value, string parameterName)
        {
            var normalized = value?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(normalized) || !SafeIdentifierRegex.IsMatch(normalized))
            {
                throw new ArgumentException("Identificador dinamico invalido", parameterName);
            }

            return normalized;
        }
    }
}
