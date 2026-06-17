using System.Text.RegularExpressions;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.CabinetIndexProviders.Radicacion;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Gabinete;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.GabineteMetadata;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.CabinetIndexProviders.Radicacion
{
    public interface IRadicacionDocumentoOrigenIndexRepository
    {
        Task<RadicacionTrdHerenciaResult> TryGetTrdHeredableAsync(
            string nombreGabineteOrigen,
            long idImagenOrigen,
            string defaultDbAlias);
    }

    public sealed class RadicacionDocumentoOrigenIndexRepository : IRadicacionDocumentoOrigenIndexRepository
    {
        private const string SourceName = "documento_origen";
        private static readonly Regex SafeTableNamePattern = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);
        private static readonly IReadOnlyDictionary<string, string> InheritedColumns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ID_EXPEDIENTE"] = "IdExpediente",
            ["EXPEDIENTE"] = "Expediente",
            ["ID_AREA"] = "IdArea",
            ["NOMBREAREA"] = "NombreArea",
            ["ID_SERIE"] = "IdSerie",
            ["NOMBRESERIE"] = "NombreSerie",
            ["ID_SUB_SERIE"] = "IdSubSerie",
            ["NOMBRESUBSERIE"] = "NombreSubSerie",
            ["ID_TIPO_EXPEDIENTE"] = "IdTipoExpediente",
            ["ID_UNIDAD_CONSERVACION"] = "IdUnidadConservacion",
            ["ID_TIPO_UNIDAD_CONSERVACION"] = "IdTipoUnidadConservacion",
            ["UNIDADCONSERVA"] = "UnidadConserva",
            ["ID_TIPO_UNIDAD_DOCUMENTAL"] = "IdTipoUnidadDocumental",
            ["ID_CLASE_DOCUMENTO"] = "IdClaseDocumento",
            ["CLASEDOCUMENTO"] = "ClaseDocumento",
            ["CLASEDOCUMENT"] = "ClaseDocumento",
            ["FECHAELABORACION"] = "FechaElaboracion"
        };
        private static readonly IReadOnlyCollection<string> RequiredTrdColumns =
        [
            "ID_AREA",
            "NOMBREAREA",
            "ID_SERIE",
            "NOMBRESERIE",
            "ID_SUB_SERIE",
            "NOMBRESUBSERIE"
        ];

        private readonly IDapperCrudEngine _engine;
        private readonly IStorageGabineteMetadataRepository _metadataRepository;

        public RadicacionDocumentoOrigenIndexRepository(
            IDapperCrudEngine engine,
            IStorageGabineteMetadataRepository metadataRepository)
        {
            _engine = engine;
            _metadataRepository = metadataRepository;
        }

        public async Task<RadicacionTrdHerenciaResult> TryGetTrdHeredableAsync(
            string nombreGabineteOrigen,
            long idImagenOrigen,
            string defaultDbAlias)
        {
            var normalizedTable = Normalize(nombreGabineteOrigen);
            if (string.IsNullOrWhiteSpace(normalizedTable))
            {
                return InvalidInput("NombreGabineteOrigen requerido");
            }

            if (!SafeTableNamePattern.IsMatch(normalizedTable))
            {
                return InvalidInput("NombreGabineteOrigen contiene caracteres no permitidos");
            }

            if (idImagenOrigen <= 0)
            {
                return InvalidInput("IdImagenOrigen invalido");
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return InvalidInput("DefaultDbAlias requerido");
            }

            IReadOnlyList<StoragePhysicalColumnMetadata> physicalColumns;
            try
            {
                physicalColumns = await _metadataRepository.GetPhysicalColumnsAsync(
                    normalizedTable,
                    defaultDbAlias.Trim());
            }
            catch (Exception ex)
            {
                return TechnicalError(
                    "RADICACION_DOCUMENTO_ORIGEN_METADATA_QUERY_FAILED",
                    ex.Message);
            }

            var availableColumns = new HashSet<string>(
                physicalColumns.Select(column => column.ColumnName),
                StringComparer.OrdinalIgnoreCase);

            if (!availableColumns.Contains("ID"))
            {
                return TechnicalError(
                    "RADICACION_DOCUMENTO_ORIGEN_METADATA_INVALID",
                    "La tabla origen no contiene columna ID");
            }

            var selectedColumns = InheritedColumns
                .Where(pair => availableColumns.Contains(pair.Key))
                .Select(pair => $"{pair.Key} AS {pair.Value}")
                .ToList();

            if (selectedColumns.Count == 0)
            {
                return TechnicalError(
                    "RADICACION_DOCUMENTO_ORIGEN_METADATA_INVALID",
                    "La tabla origen no contiene columnas heredables RADICACION");
            }

            var warnings = BuildMetadataWarnings(availableColumns);
            AddDocumentTypeWarningIfPresent(availableColumns, warnings);

            var result = await _engine.GetAllAsync<DocumentoOrigenTrdRow>(
                new QueryOptions
                {
                    TableName = normalizedTable,
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns = selectedColumns,
                    Filters = new Dictionary<string, object>
                    {
                        ["ID"] = idImagenOrigen
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                return TechnicalError(
                    "RADICACION_DOCUMENTO_ORIGEN_TRD_QUERY_FAILED",
                    result?.ErrorMessage ?? result?.Message ?? "Sin respuesta del motor de datos");
            }

            var row = result.Data?.FirstOrDefault();
            if (row == null)
            {
                return new RadicacionTrdHerenciaResult
                {
                    Status = RadicacionCabinetIndexSourceStatus.NotFound,
                    SourceName = SourceName,
                    Warnings =
                    [
                        $"Documento origen no encontrado en gabinete {normalizedTable}"
                    ]
                };
            }

            warnings.AddRange(BuildValueWarnings(row));
            return new RadicacionTrdHerenciaResult
            {
                Status = RadicacionCabinetIndexSourceStatus.Found,
                SourceName = SourceName,
                IdExpediente = row.IdExpediente,
                IdArea = row.IdArea,
                NombreArea = Normalize(row.NombreArea),
                IdSerie = row.IdSerie,
                NombreSerie = Normalize(row.NombreSerie),
                IdSubSerie = row.IdSubSerie,
                NombreSubSerie = Normalize(row.NombreSubSerie),
                IndexFields = BuildIndexFields(row),
                Warnings = warnings
            };
        }

        private static RadicacionTrdHerenciaResult InvalidInput(string message)
        {
            return new RadicacionTrdHerenciaResult
            {
                Status = RadicacionCabinetIndexSourceStatus.InvalidInput,
                SourceName = SourceName,
                ErrorCode = "RADICACION_DOCUMENTO_ORIGEN_INVALID_INPUT",
                ErrorMessage = message
            };
        }

        private static RadicacionTrdHerenciaResult TechnicalError(string code, string message)
        {
            return new RadicacionTrdHerenciaResult
            {
                Status = RadicacionCabinetIndexSourceStatus.TechnicalError,
                SourceName = SourceName,
                ErrorCode = code,
                ErrorMessage = message
            };
        }

        private static List<string> BuildMetadataWarnings(HashSet<string> availableColumns)
        {
            var warnings = new List<string>();
            foreach (var requiredColumn in RequiredTrdColumns)
            {
                if (!availableColumns.Contains(requiredColumn))
                {
                    warnings.Add($"{requiredColumn} no existe en gabinete origen");
                }
            }

            return warnings;
        }

        private static void AddDocumentTypeWarningIfPresent(HashSet<string> availableColumns, List<string> warnings)
        {
            if (availableColumns.Contains("ID_TIPODOCUMENTO") || availableColumns.Contains("TIPODOCUMENTO"))
            {
                warnings.Add("ID_TIPODOCUMENTO/TIPODOCUMENTO detectados en documento origen; se ignoran por politica frontend-owned");
            }
        }

        private static List<string> BuildValueWarnings(DocumentoOrigenTrdRow row)
        {
            var warnings = new List<string>();
            if (!row.IdArea.HasValue || row.IdArea.Value <= 0)
            {
                warnings.Add("ID_AREA no resuelto en documento origen");
            }

            if (!row.IdSerie.HasValue || row.IdSerie.Value <= 0)
            {
                warnings.Add("ID_SERIE no resuelto en documento origen");
            }

            if (!row.IdSubSerie.HasValue || row.IdSubSerie.Value <= 0)
            {
                warnings.Add("ID_SUB_SERIE no resuelto en documento origen");
            }

            return warnings;
        }

        private static string? Normalize(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private sealed class DocumentoOrigenTrdRow
        {
            public long? IdExpediente { get; init; }
            public string? Expediente { get; init; }
            public int? IdArea { get; init; }
            public string? NombreArea { get; init; }
            public int? IdSerie { get; init; }
            public string? NombreSerie { get; init; }
            public int? IdSubSerie { get; init; }
            public string? NombreSubSerie { get; init; }
            public int? IdTipoExpediente { get; init; }
            public int? IdUnidadConservacion { get; init; }
            public int? IdTipoUnidadConservacion { get; init; }
            public string? UnidadConserva { get; init; }
            public int? IdTipoUnidadDocumental { get; init; }
            public int? IdClaseDocumento { get; init; }
            public string? ClaseDocumento { get; init; }
            public object? FechaElaboracion { get; init; }
        }

        private static IReadOnlyDictionary<string, string> BuildIndexFields(DocumentoOrigenTrdRow row)
        {
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Add(fields, "ID_EXPEDIENTE", row.IdExpediente);
            Add(fields, "EXPEDIENTE", row.Expediente);
            Add(fields, "ID_TIPO_EXPEDIENTE", row.IdTipoExpediente);
            Add(fields, "ID_UNIDAD_CONSERVACION", row.IdUnidadConservacion);
            Add(fields, "ID_TIPO_UNIDAD_CONSERVACION", row.IdTipoUnidadConservacion);
            Add(fields, "UNIDADCONSERVA", row.UnidadConserva);
            Add(fields, "ID_TIPO_UNIDAD_DOCUMENTAL", row.IdTipoUnidadDocumental);
            Add(fields, "ID_CLASE_DOCUMENTO", row.IdClaseDocumento);
            Add(fields, "CLASEDOCUMENTO", row.ClaseDocumento);
            Add(fields, "FECHAELABORACION", row.FechaElaboracion);
            return fields;
        }

        private static void Add(IDictionary<string, string> fields, string name, object? value)
        {
            var normalized = value is DateTime date
                ? date.ToString("yyyy-MM-dd")
                : Normalize(value?.ToString());
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                fields[name] = normalized;
            }
        }
    }
}
