using System.Text.RegularExpressions;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.CabinetIndexProviders.Radicacion;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.CabinetIndexProviders.Radicacion
{
    public interface IRadicacionLegacySourceRepository
    {
        Task<IReadOnlyDictionary<string, string>> TryGetPlantillaGabineteIndexFieldsAsync(
            string nombreGabineteDestino,
            string? radicado,
            string defaultDbAlias);

        Task<long?> TryResolveExpedienteVinculanteAsync(
            string nombreGabinete,
            string? radicado,
            long? idTareaWorkflow,
            int? idRutaWorkflow,
            string? matriculaSii,
            string defaultDbAlias);

        Task<long?> TryResolveExpedienteFromInternalRadicadoAsync(
            string? radicado,
            string defaultDbAlias);

        Task<long?> TryResolveExpedienteFromProviderExternalAsync(
            string nombreGabinete,
            string? proveedorExterno,
            string? radicado,
            string? radicadoExterno,
            string? matriculaSii,
            string defaultDbAlias);

        Task<long?> TryResolveExpedienteFromWorkflowRelationAsync(
            long? idTareaWorkflow,
            int? idRutaWorkflow,
            string defaultDbAlias);

        Task<RadicacionDocumentoOrigenResolution> TryResolveDocumentoOrigenAsync(
            long? idRespuestaRadicado,
            long? idTareaWorkflow,
            string defaultDbAlias);
    }

    public sealed class RadicacionLegacySourceRepository : IRadicacionLegacySourceRepository
    {
        private static readonly Regex SafeIdentifierPattern = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _engine;

        public RadicacionLegacySourceRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<IReadOnlyDictionary<string, string>> TryGetPlantillaGabineteIndexFieldsAsync(
            string nombreGabineteDestino,
            string? radicado,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(nombreGabineteDestino)
                || string.IsNullOrWhiteSpace(radicado)
                || string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var radicadoField = await TryGetCampoRadicadoGabineteAsync(nombreGabineteDestino, defaultDbAlias);
            if (!string.IsNullOrWhiteSpace(radicadoField))
            {
                fields[radicadoField] = radicado.Trim();
            }

            fields["ENLASE"] = radicado.Trim();

            try
            {
                var nombrePlantilla = await TryGetNombrePlantillaRadicadoAsync(radicado, defaultDbAlias);
                if (string.IsNullOrWhiteSpace(nombrePlantilla) || !IsSafeIdentifier(nombrePlantilla))
                {
                    return fields;
                }

                var idPlantilla = await TryGetIdPlantillaRadicadoAsync(nombrePlantilla, defaultDbAlias);
                var idGabinete = await TryGetIdGabineteAsync(nombreGabineteDestino, defaultDbAlias);
                if (!idPlantilla.HasValue || !idGabinete.HasValue)
                {
                    return fields;
                }

                var mappings = await TryGetPlantillaGabineteMappingsAsync(idPlantilla.Value, idGabinete.Value, defaultDbAlias);
                if (mappings.Count == 0)
                {
                    return fields;
                }

                var selectedMappings = mappings
                    .Where(m => IsSafeIdentifier(m.NombreCampoPlantilla) && IsSafeIdentifier(m.NombreCampoGabinete))
                    .DistinctBy(m => m.NombreCampoGabinete, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (selectedMappings.Count == 0)
                {
                    return fields;
                }

                for (var offset = 0; offset < selectedMappings.Count; offset += DynamicTemplateValueRow.MaxFields)
                {
                    var chunk = selectedMappings
                        .Skip(offset)
                        .Take(DynamicTemplateValueRow.MaxFields)
                        .ToList();

                    var selectedColumns = chunk
                        .Select((m, i) => $"{m.NombreCampoPlantilla} AS {TemplateValueAlias(i)}");

                    var result = await _engine.GetAllAsync<DynamicTemplateValueRow>(
                        new QueryOptions
                        {
                            TableName = nombrePlantilla.Trim(),
                            DefaultAlias = defaultDbAlias.Trim(),
                            RawSelect = string.Join(", ", selectedColumns),
                            Filters = new Dictionary<string, object>
                            {
                                ["Consecutivo_Rad"] = radicado.Trim()
                            },
                            Limit = 1
                        });

                    if (result == null || !result.Success)
                    {
                        throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible leer plantilla radicacion para relacion gabinete");
                    }

                    var row = result.Data?.FirstOrDefault();
                    if (row == null)
                    {
                        continue;
                    }

                    for (var i = 0; i < chunk.Count; i++)
                    {
                        var normalized = Normalize(row.Get(i));
                        if (!string.IsNullOrWhiteSpace(normalized))
                        {
                            fields[chunk[i].NombreCampoGabinete] = normalized;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Campos plantilla-radicacion no aplicados", ex);
            }

            return fields;
        }

        public async Task<long?> TryResolveExpedienteVinculanteAsync(
            string nombreGabinete,
            string? radicado,
            long? idTareaWorkflow,
            int? idRutaWorkflow,
            string? matriculaSii,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return null;
            }

            var expedienteFromTemplate = await TryGetExpedienteFromRadicadoTemplateAsync(radicado, defaultDbAlias);
            if (expedienteFromTemplate.HasValue)
            {
                return expedienteFromTemplate;
            }

            var expedienteFromSii = await TryGetExpedienteFromSiiAsync(matriculaSii, nombreGabinete, defaultDbAlias);
            if (expedienteFromSii.HasValue)
            {
                return expedienteFromSii;
            }

            var expedienteFromExternal = await TryGetExpedienteFromRadicadoExternoAsync(radicado, defaultDbAlias);
            if (expedienteFromExternal.HasValue)
            {
                return expedienteFromExternal;
            }

            return await TryGetExpedienteFromWorkflowRelationAsync(idTareaWorkflow, idRutaWorkflow, defaultDbAlias);
        }

        public Task<long?> TryResolveExpedienteFromInternalRadicadoAsync(
            string? radicado,
            string defaultDbAlias)
        {
            return TryGetExpedienteFromRadicadoTemplateAsync(radicado, defaultDbAlias);
        }

        public async Task<long?> TryResolveExpedienteFromProviderExternalAsync(
            string nombreGabinete,
            string? proveedorExterno,
            string? radicado,
            string? radicadoExterno,
            string? matriculaSii,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return null;
            }

            if (string.Equals(proveedorExterno, "SII", StringComparison.OrdinalIgnoreCase))
            {
                var expedienteFromSii = await TryGetExpedienteFromSiiAsync(matriculaSii, nombreGabinete, defaultDbAlias);
                if (expedienteFromSii.HasValue)
                {
                    return expedienteFromSii;
                }
            }

            return await TryGetExpedienteFromRadicadoExternoAsync(
                string.IsNullOrWhiteSpace(radicadoExterno) ? radicado : radicadoExterno,
                defaultDbAlias);
        }

        public Task<long?> TryResolveExpedienteFromWorkflowRelationAsync(
            long? idTareaWorkflow,
            int? idRutaWorkflow,
            string defaultDbAlias)
        {
            return TryGetExpedienteFromWorkflowRelationAsync(idTareaWorkflow, idRutaWorkflow, defaultDbAlias);
        }

        public async Task<RadicacionDocumentoOrigenResolution> TryResolveDocumentoOrigenAsync(
            long? idRespuestaRadicado,
            long? idTareaWorkflow,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return RadicacionDocumentoOrigenResolution.NotFound("documento_origen_context", "DefaultDbAlias requerido");
            }

            if (idRespuestaRadicado.HasValue && idRespuestaRadicado.Value > 0)
            {
                var byRespuesta = await TryGetDocumentoOrigenByRespuestaRadicadoAsync(idRespuestaRadicado.Value, defaultDbAlias);
                if (byRespuesta.Found)
                {
                    return byRespuesta;
                }
            }

            if (idTareaWorkflow.HasValue && idTareaWorkflow.Value > 0)
            {
                return await TryGetDocumentoOrigenByWorkflowAsync(idTareaWorkflow.Value, defaultDbAlias);
            }

            return RadicacionDocumentoOrigenResolution.NotFound("documento_origen_context", "Contexto de documento origen no disponible");
        }

        private async Task<int?> TryGetIdGabineteAsync(string nombreGabinete, string defaultDbAlias)
        {
            var result = await _engine.GetAllAsync<IdGabineteRow>(
                new QueryOptions
                {
                    TableName = "system1",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["id_gabinete AS IdGabinete"],
                    Filters = new Dictionary<string, object> { ["NOMBRE"] = nombreGabinete.Trim() },
                    Limit = 1
                });

            EnsureSuccess(result, "system1");
            return result.Data?.FirstOrDefault()?.IdGabinete;
        }

        private async Task<string?> TryGetCampoRadicadoGabineteAsync(string nombreGabinete, string defaultDbAlias)
        {
            var result = await _engine.GetAllAsync<CampoRadicadoRow>(
                new QueryOptions
                {
                    TableName = "detalle_gabienete",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["CAMPO AS Campo"],
                    Filters = new Dictionary<string, object>
                    {
                        ["GABINETE"] = nombreGabinete.Trim(),
                        ["CAMPO_RADICADO"] = 1
                    },
                    Limit = 1
                });

            EnsureSuccess(result, "detalle_gabienete");
            return Normalize(result.Data?.FirstOrDefault()?.Campo);
        }

        private async Task<string?> TryGetNombrePlantillaRadicadoAsync(string radicado, string defaultDbAlias)
        {
            var result = await _engine.GetAllAsync<NombrePlantillaRow>(
                new QueryOptions
                {
                    TableName = "ra_registro_general_radicacion",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["Nombre_plantilla_radicado AS NombrePlantilla"],
                    Filters = new Dictionary<string, object> { ["Consecutivo_Rad"] = radicado.Trim() },
                    Limit = 1
                });

            EnsureSuccess(result, "ra_registro_general_radicacion");
            return Normalize(result.Data?.FirstOrDefault()?.NombrePlantilla);
        }

        private async Task<int?> TryGetIdPlantillaRadicadoAsync(string nombrePlantilla, string defaultDbAlias)
        {
            var result = await _engine.GetAllAsync<IdPlantillaRow>(
                new QueryOptions
                {
                    TableName = "system_plantilla_radicado",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["id_Plantilla AS IdPlantilla"],
                    Filters = new Dictionary<string, object> { ["Nombre_Plantilla_Radicado"] = nombrePlantilla.Trim() },
                    Limit = 1
                });

            EnsureSuccess(result, "system_plantilla_radicado");
            return result.Data?.FirstOrDefault()?.IdPlantilla;
        }

        private async Task<IReadOnlyList<PlantillaGabineteMappingRow>> TryGetPlantillaGabineteMappingsAsync(
            int idPlantilla,
            int idGabinete,
            string defaultDbAlias)
        {
            var result = await _engine.GetAllAsync<PlantillaGabineteMappingRow>(
                new QueryOptions
                {
                    TableName = "ra_relacion_plantilla_gabinete rrr",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "rcr.NOMBRE_CAMPO_PLANTILLA AS NombreCampoPlantilla",
                        "rcr.TIPO_CAMPO_PLANTILLA AS TipoCampoPlantilla",
                        "rcr.NOMBRE_CAMPO_GABINETE AS NombreCampoGabinete",
                        "rcr.TIPO_CAMPO_GABINETE AS TipoCampoGabinete",
                        "rcr.DIMENSION_CAMPO_GABINETE AS DimensionCampoGabinete"
                    ],
                    Joins =
                    [
                        "INNER JOIN ra_campos_relacionados_plantilla_gabinete rcr ON rcr.RA_RELACION_PLANTILLA_GABINETE_ID_RELACION_PLANTILLA_GABINETE = rrr.ID_RELACION_PLANTILLA_GABINETE"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["system_plantilla_radicado_id_Plantilla"] = idPlantilla,
                        ["system1_id_gabinete"] = idGabinete
                    }
                });

            EnsureSuccess(result, "ra_relacion_plantilla_gabinete");
            return result.Data?.ToList() ?? [];
        }

        private async Task<long?> TryGetExpedienteFromRadicadoTemplateAsync(string? radicado, string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(radicado))
            {
                return null;
            }

            var nombrePlantilla = await TryGetNombrePlantillaRadicadoAsync(radicado, defaultDbAlias);
            if (string.IsNullOrWhiteSpace(nombrePlantilla) || !IsSafeIdentifier(nombrePlantilla))
            {
                return null;
            }

            var result = await _engine.GetAllAsync<ExpedienteIdRow>(
                new QueryOptions
                {
                    TableName = nombrePlantilla,
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["id_Expediente AS IdExpediente"],
                    Filters = new Dictionary<string, object> { ["Consecutivo_Rad"] = radicado.Trim() },
                    Limit = 1
                });

            EnsureSuccess(result, nombrePlantilla);
            return NormalizePositive(result.Data?.FirstOrDefault()?.IdExpediente);
        }

        private async Task<long?> TryGetExpedienteFromSiiAsync(string? matriculaSii, string nombreGabinete, string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(matriculaSii) || string.IsNullOrWhiteSpace(nombreGabinete))
            {
                return null;
            }

            var result = await _engine.GetAllAsync<ExpedienteIdRow>(
                new QueryOptions
                {
                    TableName = "ra_sii_cache_exepediente",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["IdExpediente AS IdExpediente"],
                    Filters = new Dictionary<string, object>
                    {
                        ["Matricula"] = matriculaSii.Trim(),
                        ["NombreGabinete"] = nombreGabinete.Trim()
                    },
                    Limit = 1
                });

            EnsureSuccess(result, "ra_sii_cache_exepediente");
            return NormalizePositive(result.Data?.FirstOrDefault()?.IdExpediente);
        }

        private async Task<long?> TryGetExpedienteFromRadicadoExternoAsync(string? radicado, string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(radicado))
            {
                return null;
            }

            var result = await _engine.GetAllAsync<ExpedienteIdRow>(
                new QueryOptions
                {
                    TableName = "ra_relacion_radicado_externo_expediente",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["expediente_archivo_ID_EXPEDIENTE AS IdExpediente"],
                    Filters = new Dictionary<string, object> { ["RadicadoExterno"] = radicado.Trim() },
                    Limit = 1
                });

            EnsureSuccess(result, "ra_relacion_radicado_externo_expediente");
            return NormalizePositive(result.Data?.FirstOrDefault()?.IdExpediente);
        }

        private async Task<long?> TryGetExpedienteFromWorkflowRelationAsync(long? idTareaWorkflow, int? idRutaWorkflow, string defaultDbAlias)
        {
            if (!idTareaWorkflow.HasValue || idTareaWorkflow.Value <= 0 || !idRutaWorkflow.HasValue || idRutaWorkflow.Value <= 0)
            {
                return null;
            }

            var result = await _engine.GetAllAsync<ExpedienteIdRow>(
                new QueryOptions
                {
                    TableName = "ra_rel_copia_wf_produccion",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = ["id_expediente_destino AS IdExpediente"],
                    Filters = new Dictionary<string, object>
                    {
                        ["id_tarea_wf"] = idTareaWorkflow.Value,
                        ["id_ruta_wf"] = idRutaWorkflow.Value,
                        ["estado_copia_vincula"] = 2
                    },
                    OrderByFields =
                    [
                        new OrderByField { Column = "id_relacion_wf_produccion", Direction = "DESC" }
                    ],
                    Limit = 1
                });

            EnsureSuccess(result, "ra_rel_copia_wf_produccion");
            return NormalizePositive(result.Data?.FirstOrDefault()?.IdExpediente);
        }

        private async Task<RadicacionDocumentoOrigenResolution> TryGetDocumentoOrigenByRespuestaRadicadoAsync(
            long idRespuestaRadicado,
            string defaultDbAlias)
        {
            var result = await _engine.GetAllAsync<DocumentoOrigenRow>(
                new QueryOptions
                {
                    TableName = "ra_respuesta_radicado",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "ID_IMAGEN_RESPUESTA AS IdImagenOrigen",
                        "GABINETE_RESPUESTA AS NombreGabineteOrigen"
                    ],
                    Filters = new Dictionary<string, object> { ["ID_RESPUESTA_RADICADO"] = idRespuestaRadicado },
                    Limit = 1
                });

            EnsureSuccess(result, "ra_respuesta_radicado");
            return ToDocumentoOrigenResolution("ra_respuesta_radicado", result.Data?.FirstOrDefault());
        }

        private async Task<RadicacionDocumentoOrigenResolution> TryGetDocumentoOrigenByWorkflowAsync(
            long idTareaWorkflow,
            string defaultDbAlias)
        {
            var result = await _engine.GetAllAsync<DocumentoOrigenRow>(
                new QueryOptions
                {
                    TableName = "ra_respuesta_radicado",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "ID_IMAGEN_RESPUESTA AS IdImagenOrigen",
                        "GABINETE_RESPUESTA AS NombreGabineteOrigen"
                    ],
                    Filters = new Dictionary<string, object> { ["ID_TAREA_WF"] = idTareaWorkflow },
                    OrderByFields =
                    [
                        new OrderByField { Column = "ID_RESPUESTA_RADICADO", Direction = "DESC" }
                    ],
                    Limit = 1
                });

            EnsureSuccess(result, "ra_respuesta_radicado");
            return ToDocumentoOrigenResolution("ra_respuesta_radicado_id_tarea_wf", result.Data?.FirstOrDefault());
        }

        private static RadicacionDocumentoOrigenResolution ToDocumentoOrigenResolution(string sourceName, DocumentoOrigenRow? row)
        {
            if (row == null
                || row.IdImagenOrigen.GetValueOrDefault() <= 0
                || string.IsNullOrWhiteSpace(row.NombreGabineteOrigen))
            {
                return RadicacionDocumentoOrigenResolution.NotFound(sourceName, "Documento origen no resuelto");
            }

            return new RadicacionDocumentoOrigenResolution
            {
                Found = true,
                SourceName = sourceName,
                NombreGabineteOrigen = row.NombreGabineteOrigen.Trim(),
                IdImagenOrigen = row.IdImagenOrigen
            };
        }

        private static string TemplateValueAlias(int index) => "F" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);

        private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static long? NormalizePositive(long? value) => value.HasValue && value.Value > 0 ? value.Value : null;

        private static bool IsSafeIdentifier(string value) => SafeIdentifierPattern.IsMatch(value.Trim());

        private static void EnsureSuccess<T>(QueryResult<T>? result, string source) where T : class
        {
            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? $"No fue posible consultar {source}");
            }
        }

        private sealed class IdGabineteRow { public int? IdGabinete { get; init; } }
        private sealed class CampoRadicadoRow { public string? Campo { get; init; } }
        private sealed class NombrePlantillaRow { public string? NombrePlantilla { get; init; } }
        private sealed class IdPlantillaRow { public int? IdPlantilla { get; init; } }
        private sealed class ExpedienteIdRow { public long? IdExpediente { get; init; } }
        private sealed class DocumentoOrigenRow
        {
            public long? IdImagenOrigen { get; init; }
            public string? NombreGabineteOrigen { get; init; }
        }

        private sealed class DynamicTemplateValueRow
        {
            public const int MaxFields = 40;

            public string? F0 { get; init; }
            public string? F1 { get; init; }
            public string? F2 { get; init; }
            public string? F3 { get; init; }
            public string? F4 { get; init; }
            public string? F5 { get; init; }
            public string? F6 { get; init; }
            public string? F7 { get; init; }
            public string? F8 { get; init; }
            public string? F9 { get; init; }
            public string? F10 { get; init; }
            public string? F11 { get; init; }
            public string? F12 { get; init; }
            public string? F13 { get; init; }
            public string? F14 { get; init; }
            public string? F15 { get; init; }
            public string? F16 { get; init; }
            public string? F17 { get; init; }
            public string? F18 { get; init; }
            public string? F19 { get; init; }
            public string? F20 { get; init; }
            public string? F21 { get; init; }
            public string? F22 { get; init; }
            public string? F23 { get; init; }
            public string? F24 { get; init; }
            public string? F25 { get; init; }
            public string? F26 { get; init; }
            public string? F27 { get; init; }
            public string? F28 { get; init; }
            public string? F29 { get; init; }
            public string? F30 { get; init; }
            public string? F31 { get; init; }
            public string? F32 { get; init; }
            public string? F33 { get; init; }
            public string? F34 { get; init; }
            public string? F35 { get; init; }
            public string? F36 { get; init; }
            public string? F37 { get; init; }
            public string? F38 { get; init; }
            public string? F39 { get; init; }

            public string? Get(int index)
            {
                return index switch
                {
                    0 => F0,
                    1 => F1,
                    2 => F2,
                    3 => F3,
                    4 => F4,
                    5 => F5,
                    6 => F6,
                    7 => F7,
                    8 => F8,
                    9 => F9,
                    10 => F10,
                    11 => F11,
                    12 => F12,
                    13 => F13,
                    14 => F14,
                    15 => F15,
                    16 => F16,
                    17 => F17,
                    18 => F18,
                    19 => F19,
                    20 => F20,
                    21 => F21,
                    22 => F22,
                    23 => F23,
                    24 => F24,
                    25 => F25,
                    26 => F26,
                    27 => F27,
                    28 => F28,
                    29 => F29,
                    30 => F30,
                    31 => F31,
                    32 => F32,
                    33 => F33,
                    34 => F34,
                    35 => F35,
                    36 => F36,
                    37 => F37,
                    38 => F38,
                    39 => F39,
                    _ => null
                };
            }
        }

        private sealed class PlantillaGabineteMappingRow
        {
            public string NombreCampoPlantilla { get; init; } = string.Empty;
            public string? TipoCampoPlantilla { get; init; }
            public string NombreCampoGabinete { get; init; } = string.Empty;
            public string? TipoCampoGabinete { get; init; }
            public int? DimensionCampoGabinete { get; init; }
        }
    }
}
