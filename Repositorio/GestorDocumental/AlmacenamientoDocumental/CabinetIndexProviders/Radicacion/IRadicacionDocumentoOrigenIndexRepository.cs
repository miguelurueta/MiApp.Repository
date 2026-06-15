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
        private static readonly IReadOnlyDictionary<string, string> TrdColumns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ID_AREA"] = "IdArea",
            ["NOMBREAREA"] = "NombreArea",
            ["ID_SERIE"] = "IdSerie",
            ["NOMBRESERIE"] = "NombreSerie",
            ["ID_SUB_SERIE"] = "IdSubSerie",
            ["NOMBRESUBSERIE"] = "NombreSubSerie"
        };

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

            var selectedColumns = TrdColumns
                .Where(pair => availableColumns.Contains(pair.Key))
                .Select(pair => $"{pair.Key} AS {pair.Value}")
                .ToList();

            if (selectedColumns.Count == 0)
            {
                return TechnicalError(
                    "RADICACION_DOCUMENTO_ORIGEN_METADATA_INVALID",
                    "La tabla origen no contiene columnas TRD heredables");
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
                IdArea = row.IdArea,
                NombreArea = Normalize(row.NombreArea),
                IdSerie = row.IdSerie,
                NombreSerie = Normalize(row.NombreSerie),
                IdSubSerie = row.IdSubSerie,
                NombreSubSerie = Normalize(row.NombreSubSerie),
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
            foreach (var requiredColumn in TrdColumns.Keys)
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
            public int? IdArea { get; init; }
            public string? NombreArea { get; init; }
            public int? IdSerie { get; init; }
            public string? NombreSerie { get; init; }
            public int? IdSubSerie { get; init; }
            public string? NombreSubSerie { get; init; }
        }
    }
}
