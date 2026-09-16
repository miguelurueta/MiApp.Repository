using System.Globalization;
using System.Text.RegularExpressions;
using MiApp.Models.Models.Radicacion.ConsultaPrevia;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Autocomplete
{
    public interface IConsultaPreviaRadicadoAutocompleteRepository
    {
        Task<ConsultaPreviaRadicadoAutocompleteResult> GetDistinctValuesAsync(
            ConsultaPreviaRadicadoAutocompleteQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);
    }

    public sealed class ConsultaPreviaRadicadoAutocompleteRepository : IConsultaPreviaRadicadoAutocompleteRepository
    {
        private const string TableName = "rad_gestion AS r";
        private const int MaxLimit = 50;
        private static readonly Regex AllowedColumn = new(@"^r\.[A-Za-z0-9_]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public ConsultaPreviaRadicadoAutocompleteRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<ConsultaPreviaRadicadoAutocompleteResult> GetDistinctValuesAsync(
            ConsultaPreviaRadicadoAutocompleteQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            Validate(query, defaultDbAlias);
            cancellationToken.ThrowIfCancellationRequested();

            var column = query.Campo.Columna;
            var parameters = new Dictionary<string, object>
            {
                ["idPlantilla"] = query.IdPlantilla,
                ["tipoCodigo"] = query.Tipo.Equals("saliente", StringComparison.OrdinalIgnoreCase) ? 2 : 1
            };
            var conditions = new List<string>
            {
                "r.System_Plantilla_Radicado_id_Plantilla = @idPlantilla",
                "r.Tipo_radicado_plantilla = @tipoCodigo",
                $"{column} IS NOT NULL",
                $"LTRIM(RTRIM(CAST({column} AS CHAR))) <> ''"
            };

            if (!string.IsNullOrWhiteSpace(query.Texto))
            {
                conditions.Add($"CAST({column} AS CHAR) LIKE @texto");
                parameters["texto"] = $"%{query.Texto.Trim()}%";
            }

            var options = new QueryOptions
            {
                TableName = TableName,
                RawSelect = $"DISTINCT CAST({column} AS CHAR) AS Value",
                SubQuery = "WHERE " + string.Join(" AND ", conditions),
                RawParameters = parameters,
                OrderByFields = [new OrderByField { Column = "Value", Direction = "ASC" }],
                Limit = query.Limite + 1,
                DefaultAlias = defaultDbAlias
            };

            var result = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoAutocompleteRow>(options);
            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? result?.Message ?? "No fue posible consultar valores de autocomplete.");
            }

            var values = (result.Data ?? [])
                .Select(row => Convert.ToString(row.Value, CultureInfo.InvariantCulture)?.Trim())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return new ConsultaPreviaRadicadoAutocompleteResult
            {
                Values = values.Take(query.Limite).Cast<string>().ToArray(),
                HasMore = values.Length > query.Limite
            };
        }

        private static void Validate(ConsultaPreviaRadicadoAutocompleteQuery query, string defaultDbAlias)
        {
            ArgumentNullException.ThrowIfNull(query);
            if (query.IdPlantilla <= 0
                || query.Tipo is not ("entrante" or "saliente")
                || query.Limite < 1
                || query.Limite > MaxLimit
                || string.IsNullOrWhiteSpace(defaultDbAlias)
                || query.Campo == null
                || !query.Campo.Visible
                || !query.Campo.Consultable
                || !AllowedColumn.IsMatch(query.Campo.Columna ?? string.Empty))
            {
                throw new ArgumentException("La consulta de autocomplete no contiene un campo autorizado.", nameof(query));
            }
        }
    }
}
