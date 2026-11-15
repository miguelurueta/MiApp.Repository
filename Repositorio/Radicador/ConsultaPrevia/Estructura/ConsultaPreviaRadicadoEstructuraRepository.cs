using MiApp.Repository.Repositorio.DataAccess;
using MiApp.Models.Models.Radicacion.ConsultaPrevia;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Estructura
{
    public interface IConsultaPreviaRadicadoEstructuraRepository
    {
        /// <summary>Consulta configuración de campos de la plantilla sin perder causa de fallo del proveedor.</summary>
        /// <param name="query">Plan interno normalizado con la plantilla o identidad resuelta y campos permitidos.</param>
        /// <param name="defaultDbAlias">Alias obtenido del contexto autenticado, nunca del request documental.</param>
        /// <param name="requestId">Correlación del caso de uso; no se usa para construir SQL.</param>
        /// <param name="cancellationToken">Cancelación antes, después y entre las lecturas; el motor legado no interrumpe SQL ya enviado.</param>
        /// <returns>Metadata ordenada de la plantilla o diagnóstico interno preservado ante fallo.</returns>
        Task<IReadOnlyList<ConsultaPreviaRadicadoCampoMetadata>> GetCamposEstructuraAsync(
            ConsultaPreviaRadicadoEstructuraQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);
    }

    public sealed class ConsultaPreviaRadicadoEstructuraRepository : IConsultaPreviaRadicadoEstructuraRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public ConsultaPreviaRadicadoEstructuraRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <summary>Consulta configuración de campos de la plantilla sin perder causa de fallo del proveedor.</summary>
        /// <param name="query">Plan interno normalizado con la plantilla o identidad resuelta y campos permitidos.</param>
        /// <param name="defaultDbAlias">Alias obtenido del contexto autenticado, nunca del request documental.</param>
        /// <param name="requestId">Correlación del caso de uso; no se usa para construir SQL.</param>
        /// <param name="cancellationToken">Cancelación antes, después y entre las lecturas; el motor legado no interrumpe SQL ya enviado.</param>
        /// <returns>Metadata ordenada de la plantilla o diagnóstico interno preservado ante fallo.</returns>
        public async Task<IReadOnlyList<ConsultaPreviaRadicadoCampoMetadata>> GetCamposEstructuraAsync(
            ConsultaPreviaRadicadoEstructuraQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(query);
            cancellationToken.ThrowIfCancellationRequested();

            var options = new QueryOptions
            {
                TableName = "detalle_plantilla_radicado",
                RawSelect = "System_Plantilla_Radicado_id_Plantilla AS IdPlantilla, "
                    + "Campo_Plantilla AS NombreCampo, Alias_Campo AS Etiqueta, Tipo_Campo AS TipoCampo, "
                    + "Comportamiento_Campo AS ComportamientoCampo, "
                    + "CASE WHEN Campo_Plantilla IN ('CITARADICADO', 'FECHALIMITERESPUESTA') THEN 1 ELSE 0 END AS CampoSistema, "
                    + "Orden_Campo AS Orden, Estado_Campo AS Visible, Campo_Obligatorio AS Requerido, "
                    + "tam_campo AS LongitudMaxima",
                Filters = new Dictionary<string, object>
                {
                    ["System_Plantilla_Radicado_id_Plantilla"] = query.IdPlantilla
                },
                OrderByFields =
                [
                    new OrderByField { Column = "Orden_Campo", Direction = "ASC" },
                    new OrderByField { Column = "id_detalle_plantilla_radicado", Direction = "ASC" }
                ],
                Limit = 100,
                EnableAudit = false,
                DefaultAlias = defaultDbAlias
            };

            var result = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoCampoMetadata>(options);
            if (result == null || !result.Success)
            {
                var diagnostico = new DatabaseOperationDiagnostics();
                diagnostico.Capture("read-consulta-previa-structure", result?.Cause);
                throw new DatabaseOperationDiagnosticException(diagnostico);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return result.Data?.ToArray() ?? [];
        }
    }
}
