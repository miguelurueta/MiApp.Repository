using System.Text.RegularExpressions;
using MiApp.Repository.Repositorio.DataAccess;
using MiApp.Repository.Repositorio.Radicador.ResolucionDocumental;
using MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Query;
using System.Globalization;
using System.Text.RegularExpressions;
using MiApp.Models.Models.Radicacion.ConsultaPrevia;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Autocomplete
{
    public interface IConsultaPreviaRadicadoAutocompleteRepository
    {
        /// <summary>Consulta sugerencias distintas en la tabla y plantilla acreditadas conservando límite y orden.</summary>
        /// <param name="query">Plan interno normalizado con la plantilla o identidad resuelta y campos permitidos.</param>
        /// <param name="defaultDbAlias">Alias obtenido del contexto autenticado, nunca del request documental.</param>
        /// <param name="requestId">Correlación del caso de uso; no se usa para construir SQL.</param>
        /// <param name="cancellationToken">Cancelación antes, después y entre las lecturas; el motor legado no interrumpe SQL ya enviado.</param>
        /// <returns>Valores normalizados y HasMore con limite+1; no ejecuta COUNT.</returns>
        Task<ConsultaPreviaRadicadoAutocompleteResult> GetDistinctValuesAsync(
            ConsultaPreviaRadicadoAutocompleteQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);
    }

    public sealed class ConsultaPreviaRadicadoAutocompleteRepository : IConsultaPreviaRadicadoAutocompleteRepository
    {
        private const int MaxLimit = 50;
        private static readonly Regex AllowedColumn = new(@"^r\.[A-Za-z0-9_]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly IFuenteDocumentalConsultaPreviaRepository? _fuente;

        /// <summary>Compone lectura normalizada y acreditación de fuente, conservando las llamadas existentes sin alterar el contrato HTTP.</summary>
        /// <param name="dapperCrudEngine">Motor existente para consultas parametrizadas.</param>
        /// <param name="fuente">Validador de fuente y columnas; se construye con las dependencias ya registradas durante la transición si no está registrado.</param>
        /// <param name="fabrica">Fábrica autenticada ya existente en la composición previa.</param>
        /// <param name="resolucion">Capacidad documental de SCRUM-491 que acredita tabla e identidad.</param>
        public ConsultaPreviaRadicadoAutocompleteRepository(IDapperCrudEngine dapperCrudEngine,
            IFuenteDocumentalConsultaPreviaRepository? fuente = null, IDbConnectionFactory? fabrica = null,
            IResolucionDocumentoRadicacionRepository? resolucion = null)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _fuente = fuente ?? (fabrica is not null && resolucion is not null
                ? new FuenteDocumentalConsultaPreviaRepository(fabrica, resolucion) : null);
        }

        /// <summary>Consulta sugerencias distintas en la tabla y plantilla acreditadas conservando límite y orden.</summary>
        /// <param name="query">Plan interno normalizado con la plantilla o identidad resuelta y campos permitidos.</param>
        /// <param name="defaultDbAlias">Alias obtenido del contexto autenticado, nunca del request documental.</param>
        /// <param name="requestId">Correlación del caso de uso; no se usa para construir SQL.</param>
        /// <param name="cancellationToken">Cancelación antes, después y entre las lecturas; el motor legado no interrumpe SQL ya enviado.</param>
        /// <returns>Valores normalizados y HasMore con limite+1; no ejecuta COUNT.</returns>
        public async Task<ConsultaPreviaRadicadoAutocompleteResult> GetDistinctValuesAsync(
            ConsultaPreviaRadicadoAutocompleteQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            ValidarConsultaAutocomplete(query, defaultDbAlias);
            cancellationToken.ThrowIfCancellationRequested();
            var diagnostico = new DatabaseOperationDiagnostics();
            try
            {
                if (_fuente is null)
                {
                    diagnostico.Capture("consulta-previa-documental-ContextoInvalido", null);
                    throw new DatabaseOperationDiagnosticException(diagnostico);
                }
                var plantilla = await _fuente.AcreditarPlantillaConsultaPreviaAsync(query.IdPlantilla, query.Tipo,
                    defaultDbAlias, query.PlantillaResuelta, query.AliasResuelto, diagnostico, cancellationToken);
                await _fuente.ValidarColumnasConsultaPreviaAsync(plantilla.Tabla,
                    new[] { query.Campo.Columna, "r.System_Plantilla_Radicado_id_Plantilla" }, defaultDbAlias, diagnostico, cancellationToken);


                var column = query.Campo.Columna;
                var parameters = new Dictionary<string, object>
                {
                    ["idPlantilla"] = query.IdPlantilla
                };
                var conditions = new List<string>
                {
                    "r.System_Plantilla_Radicado_id_Plantilla = @idPlantilla",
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
                    TableName = plantilla.Tabla + " AS r",
                    RawSelect = $"DISTINCT CAST({column} AS CHAR) AS Value",
                    SubQuery = "WHERE " + string.Join(" AND ", conditions),
                    RawParameters = parameters,
                    OrderByFields = [new OrderByField { Column = "Value", Direction = "ASC" }],
                    Limit = query.Limite + 1,
                    EnableAudit = false,
                    DefaultAlias = defaultDbAlias
                };

                var result = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoAutocompleteRow>(options);
                if (result == null || !result.Success)
                {
                    diagnostico.Capture("read-consulta-previa-autocomplete", result?.Cause);
                    throw new DatabaseOperationDiagnosticException(diagnostico);
                }

                cancellationToken.ThrowIfCancellationRequested();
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
            catch (OperationCanceledException) { throw; }
            catch (DatabaseOperationDiagnosticException) { throw; }
            catch (Exception causa)
            {
                diagnostico.Capture("read-consulta-previa-autocomplete", causa);
                throw new DatabaseOperationDiagnosticException(diagnostico);
            }
        }

        /// <summary>Rechaza entradas sin campo permitido o límites válidos antes de consultar documentos.</summary>
        /// <param name="query">Plan de campo visible y consultable con límites del servidor.</param>
        /// <param name="defaultDbAlias">Alias autenticado requerido para toda lectura.</param>
        private static void ValidarConsultaAutocomplete(ConsultaPreviaRadicadoAutocompleteQuery query, string defaultDbAlias)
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
