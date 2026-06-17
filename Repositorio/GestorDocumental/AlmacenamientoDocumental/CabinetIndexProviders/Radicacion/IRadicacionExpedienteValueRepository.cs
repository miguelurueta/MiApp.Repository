using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.CabinetIndexProviders.Radicacion;
using MiApp.Repository.DataAccess;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.CabinetIndexProviders.Radicacion
{
    public interface IRadicacionExpedienteValueRepository
    {
        Task<RadicacionTrdHerenciaResult> TryGetTrdHeredableAsync(
            long idExpediente,
            string nombreGabineteDestino,
            string defaultDbAlias = "DA");
    }

    public sealed class RadicacionExpedienteValueRepository : IRadicacionExpedienteValueRepository
    {
        private const string SourceName = "expediente_archivo";
        private static readonly Regex SafeIdentifierPattern = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _engine;

        public RadicacionExpedienteValueRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<RadicacionTrdHerenciaResult> TryGetTrdHeredableAsync(
            long idExpediente,
            string nombreGabineteDestino,
            string defaultDbAlias = "DA")
        {
            if (idExpediente <= 0)
            {
                return InvalidInput(idExpediente, "IdExpediente invalido");
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return InvalidInput(idExpediente, "DefaultDbAlias requerido");
            }

            if (string.IsNullOrWhiteSpace(nombreGabineteDestino))
            {
                return InvalidInput(idExpediente, "NombreGabineteDestino requerido");
            }

            var result = await _engine.GetAllAsync<ExpedienteTrdRow>(
                new QueryOptions
                {
                    TableName = "expediente_archivo",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "ID_EXPEDIENTE AS IdExpediente",
                        "CODIGO_AREA_TRD AS IdArea",
                        "NOMBRE_AREA_TRD AS NombreArea",
                        "CODIGO_SERIE_TRD AS IdSerie",
                        "NOMBRE_SERIE_TRD AS NombreSerie",
                        "CODIGO_SUB_SERIE_TRD AS IdSubSerie",
                        "NOMBRE_SUBSERIE_TRD AS NombreSubSerie",
                        "RA_TIP_EXPE_ID_TIPO_EXPEDIENTE AS IdTipoExpediente",
                        "CODIGO_UNICO AS Expediente",
                        "ID_TIPO_UNIDAD_DOCUMENTAL AS IdTipoUnidadDocumental"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_EXPEDIENTE"] = idExpediente
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                return new RadicacionTrdHerenciaResult
                {
                    Status = RadicacionCabinetIndexSourceStatus.TechnicalError,
                    SourceName = SourceName,
                    IdExpediente = idExpediente,
                    ErrorCode = "RADICACION_EXPEDIENTE_TRD_QUERY_FAILED",
                    ErrorMessage = result?.ErrorMessage ?? result?.Message ?? "Sin respuesta del motor de datos"
                };
            }

            var row = result.Data?.FirstOrDefault();
            if (row == null)
            {
                return RadicacionTrdHerenciaResult.NotFound(
                    idExpediente,
                    SourceName,
                    "Expediente no encontrado para herencia TRD RADICACION");
            }

            var warnings = BuildWarnings(row);
            var indexFields = new Dictionary<string, string>(
                BuildIndexFields(row),
                StringComparer.OrdinalIgnoreCase);

            try
            {
                foreach (var pair in await TryGetMappedExpedienteGabineteFieldsAsync(
                    idExpediente,
                    nombreGabineteDestino,
                    defaultDbAlias.Trim()))
                {
                    indexFields[pair.Key] = pair.Value;
                }
            }
            catch (Exception ex)
            {
                warnings.Add("Relacion expediente-gabinete no aplicada: " + ex.Message);
            }

            return new RadicacionTrdHerenciaResult
            {
                Status = RadicacionCabinetIndexSourceStatus.Found,
                SourceName = SourceName,
                IdExpediente = row.IdExpediente,
                IdTipoExpediente = row.IdTipoExpediente,
                IdTipoUnidadDocumental = row.IdTipoUnidadDocumental,
                Expediente = Normalize(row.Expediente),
                IdArea = row.IdArea,
                NombreArea = Normalize(row.NombreArea),
                IdSerie = row.IdSerie,
                NombreSerie = Normalize(row.NombreSerie),
                IdSubSerie = row.IdSubSerie,
                NombreSubSerie = Normalize(row.NombreSubSerie),
                IndexFields = indexFields,
                Warnings = warnings
            };
        }

        private static RadicacionTrdHerenciaResult InvalidInput(long idExpediente, string message)
        {
            return new RadicacionTrdHerenciaResult
            {
                Status = RadicacionCabinetIndexSourceStatus.InvalidInput,
                SourceName = SourceName,
                IdExpediente = idExpediente > 0 ? idExpediente : null,
                ErrorCode = "RADICACION_EXPEDIENTE_TRD_INVALID_INPUT",
                ErrorMessage = message
            };
        }

        private static List<string> BuildWarnings(ExpedienteTrdRow row)
        {
            var warnings = new List<string>();
            if (!row.IdArea.HasValue || row.IdArea.Value <= 0)
            {
                warnings.Add("CODIGO_AREA_TRD no resuelto en expediente_archivo");
            }

            if (!row.IdSerie.HasValue || row.IdSerie.Value <= 0)
            {
                warnings.Add("CODIGO_SERIE_TRD no resuelto en expediente_archivo");
            }

            if (!row.IdSubSerie.HasValue || row.IdSubSerie.Value <= 0)
            {
                warnings.Add("CODIGO_SUB_SERIE_TRD no resuelto en expediente_archivo");
            }

            return warnings;
        }

        private static string? Normalize(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private async Task<IReadOnlyDictionary<string, string>> TryGetMappedExpedienteGabineteFieldsAsync(
            long idExpediente,
            string nombreGabineteDestino,
            string defaultDbAlias)
        {
            var idGabinete = await TryGetIdGabineteAsync(nombreGabineteDestino, defaultDbAlias);
            if (!idGabinete.HasValue)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            var idRelacion = await TryGetDefaultRelationAsync(idGabinete.Value, defaultDbAlias);
            if (!idRelacion.HasValue)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            var mappings = await TryGetRelationMappingsAsync(idRelacion.Value, defaultDbAlias);
            var selectedMappings = mappings
                .Where(m => IsSafeIdentifier(m.NombreCampoExpediente) && IsSafeIdentifier(m.NombreCampoGabinete))
                .DistinctBy(m => m.NombreCampoGabinete, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (selectedMappings.Count == 0)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var offset = 0; offset < selectedMappings.Count; offset += DynamicTemplateValueRow.MaxFields)
            {
                var chunk = selectedMappings
                    .Skip(offset)
                    .Take(DynamicTemplateValueRow.MaxFields)
                    .ToList();

                var selectedColumns = chunk
                    .Select((m, i) => $"{m.NombreCampoExpediente} AS {TemplateValueAlias(i)}");

                var result = await _engine.GetAllAsync<DynamicTemplateValueRow>(
                    new QueryOptions
                    {
                        TableName = "expediente_archivo",
                        DefaultAlias = defaultDbAlias,
                        RawSelect = string.Join(", ", selectedColumns),
                        Filters = new Dictionary<string, object>
                        {
                            ["ID_EXPEDIENTE"] = idExpediente
                        },
                        Limit = 1
                    });

                if (result == null || !result.Success)
                {
                    throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible leer expediente_archivo para relacion gabinete");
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

            return fields;
        }

        private async Task<int?> TryGetIdGabineteAsync(string nombreGabinete, string defaultDbAlias)
        {
            var result = await _engine.GetAllAsync<IdGabineteRow>(
                new QueryOptions
                {
                    TableName = "system1",
                    DefaultAlias = defaultDbAlias,
                    Columns = ["id_gabinete AS IdGabinete"],
                    Filters = new Dictionary<string, object> { ["NOMBRE"] = nombreGabinete.Trim() },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible consultar system1");
            }

            return result.Data?.FirstOrDefault()?.IdGabinete;
        }

        private async Task<int?> TryGetDefaultRelationAsync(int idGabinete, string defaultDbAlias)
        {
            var result = await _engine.GetAllAsync<RelacionGabineteExpedienteRow>(
                new QueryOptions
                {
                    TableName = "ra_gabexp_relacion_index_gabinete_expediente",
                    DefaultAlias = defaultDbAlias,
                    Columns = ["id_relacion_gab_expe AS IdRelacion"],
                    Filters = new Dictionary<string, object>
                    {
                        ["system1_id_gabinete"] = idGabinete,
                        ["default_relacion"] = 1
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible consultar relacion expediente-gabinete");
            }

            return result.Data?.FirstOrDefault()?.IdRelacion;
        }

        private async Task<IReadOnlyList<RelacionCampoExpedienteGabineteRow>> TryGetRelationMappingsAsync(
            int idRelacion,
            string defaultDbAlias)
        {
            var result = await _engine.GetAllAsync<RelacionCampoExpedienteGabineteRow>(
                new QueryOptions
                {
                    TableName = "ra_gabexp_relacion_campos_gabinete_expediente rel",
                    DefaultAlias = defaultDbAlias,
                    Columns =
                    [
                        "cde.nombre_campo AS NombreCampoExpediente",
                        "cde.tipo_campo AS TipoCampoExpediente",
                        "cde.longitud_campo AS LongitudCampoExpediente",
                        "dg.CAMPO AS NombreCampoGabinete",
                        "dg.TIPO AS TipoCampoGabinete"
                    ],
                    Joins =
                    [
                        "INNER JOIN ra_gabexp_campos_detalle_expediente cde ON cde.id_campo_detalle_expediente = rel.ra_gabexp_campos_detalle_expediente_id_campo_detalle_expediente",
                        "INNER JOIN detalle_gabienete dg ON dg.id_detalle_gabinete = rel.detalle_gabienete_id_detalle_gabinete"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ra_gabexp_relacion_index_gabinete_expediente_id_relacion_gab_expe"] = idRelacion
                    }
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible consultar mapeo expediente-gabinete");
            }

            return result.Data?.ToList() ?? [];
        }

        private static IReadOnlyDictionary<string, string> BuildIndexFields(ExpedienteTrdRow row)
        {
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Add(fields, "ID_EXPEDIENTE", row.IdExpediente);
            Add(fields, "ID_TIPO_EXPEDIENTE", row.IdTipoExpediente);
            Add(fields, "EXPEDIENTE", row.Expediente);
            Add(fields, "ID_TIPO_UNIDAD_DOCUMENTAL", row.IdTipoUnidadDocumental);
            return fields;
        }

        private static void Add(IDictionary<string, string> fields, string name, object? value)
        {
            var normalized = Normalize(value?.ToString());
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                fields[name] = normalized;
            }
        }

        private static string TemplateValueAlias(int index) => "F" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);

        private static bool IsSafeIdentifier(string value) => SafeIdentifierPattern.IsMatch(value.Trim());

        private sealed class ExpedienteTrdRow
        {
            public long IdExpediente { get; init; }
            public int? IdArea { get; init; }
            public string? NombreArea { get; init; }
            public int? IdSerie { get; init; }
            public string? NombreSerie { get; init; }
            public int? IdSubSerie { get; init; }
            public string? NombreSubSerie { get; init; }
            public int? IdTipoExpediente { get; init; }
            public string? Expediente { get; init; }
            public int? IdTipoUnidadDocumental { get; init; }
        }

        private sealed class IdGabineteRow { public int? IdGabinete { get; init; } }
        private sealed class RelacionGabineteExpedienteRow { public int? IdRelacion { get; init; } }
        private sealed class RelacionCampoExpedienteGabineteRow
        {
            public string NombreCampoExpediente { get; init; } = string.Empty;
            public string? TipoCampoExpediente { get; init; }
            public int? LongitudCampoExpediente { get; init; }
            public string NombreCampoGabinete { get; init; } = string.Empty;
            public string? TipoCampoGabinete { get; init; }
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
    }
}
