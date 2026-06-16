using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.CabinetIndexProviders.Radicacion;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.CabinetIndexProviders.Radicacion
{
    public interface IRadicacionExpedienteValueRepository
    {
        Task<RadicacionTrdHerenciaResult> TryGetTrdHeredableAsync(
            long idExpediente,
            string defaultDbAlias);
    }

    public sealed class RadicacionExpedienteValueRepository : IRadicacionExpedienteValueRepository
    {
        private const string SourceName = "expediente_archivo";
        private readonly IDapperCrudEngine _engine;

        public RadicacionExpedienteValueRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<RadicacionTrdHerenciaResult> TryGetTrdHeredableAsync(
            long idExpediente,
            string defaultDbAlias)
        {
            if (idExpediente <= 0)
            {
                return InvalidInput(idExpediente, "IdExpediente invalido");
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return InvalidInput(idExpediente, "DefaultDbAlias requerido");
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
                        "NOMBRE_SUBSERIE_TRD AS NombreSubSerie"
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

        private sealed class ExpedienteTrdRow
        {
            public long IdExpediente { get; init; }
            public int? IdArea { get; init; }
            public string? NombreArea { get; init; }
            public int? IdSerie { get; init; }
            public string? NombreSerie { get; init; }
            public int? IdSubSerie { get; init; }
            public string? NombreSubSerie { get; init; }
        }
    }
}
