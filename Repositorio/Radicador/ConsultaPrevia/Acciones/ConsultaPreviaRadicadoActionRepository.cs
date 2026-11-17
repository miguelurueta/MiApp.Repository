using Dapper;
using MiApp.Repository.Repositorio.Radicador.ResolucionDocumental;
using MiApp.Models.Models.Radicacion.ConsultaPrevia;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Acciones
{
    public interface IConsultaPreviaRadicadoActionRepository
    {
        Task<ConsultaPreviaRadicadoRelacionRadicadoModel?> GetRadicadoAsync(
            string radicado,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        Task<bool> RadicadoExistsAsync(
            string radicado,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        Task<ConsultaPreviaRadicadoReferenciasEspecialesOrigenModel?> GetReferenciasEspecialesOrigenAsync(
            string radicado,
            long idPlantilla,
            string tipo,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        Task<bool> TerceroExternoExistsAsync(
            long idTerceroExterno,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        Task<ConsultaPreviaRadicadoRelacionResult> AnexarExpedienteAsync(
            ConsultaPreviaRadicadoAnexarExpedienteCommand command,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        Task<ConsultaPreviaRadicadoRelacionResult> RelacionarRadicadosAsync(
            ConsultaPreviaRadicadoRelacionCommand command,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);
    }

    public sealed partial class ConsultaPreviaRadicadoActionRepository : IConsultaPreviaRadicadoActionRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly IDbConnectionFactory _dbConnectionFactory;
        private readonly IResolucionDocumentoRadicacionRepository? _resolvedorDocumental;

        /// <summary>Compone acciones y resolución documental sin alterar las dependencias de copiar datos.</summary>
        /// <param name="dapperCrudEngine">Motor existente de lecturas parametrizadas.</param>
        /// <param name="dbConnectionFactory">Fábrica de la conexión propietaria para escrituras.</param>
        /// <param name="resolvedorDocumental">Resolvedor compartido del contexto; obligatorio al ejecutar acciones documentales.</param>
        public ConsultaPreviaRadicadoActionRepository(
            IDapperCrudEngine dapperCrudEngine,
            IDbConnectionFactory dbConnectionFactory,
            IResolucionDocumentoRadicacionRepository? resolvedorDocumental = null)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _dbConnectionFactory = dbConnectionFactory;
            _resolvedorDocumental = resolvedorDocumental;
        }

        /// <summary>Consulta una identidad completa y su expediente en la tabla configurada, sin elegir referencias ambiguas.</summary>
        /// <param name="radicado">Consecutivo completo que debe coincidir con el índice general.</param>
        /// <param name="defaultDbAlias">Alias del contexto autenticado.</param>
        /// <param name="requestId">Correlación del recorrido; no forma parte del filtro SQL.</param>
        /// <param name="cancellationToken">Cancelación entre resolución y proyección.</param>
        /// <returns>Documento acreditado o nulo por referencia ausente; los fallos conservan diagnóstico interno.</returns>
        public Task<ConsultaPreviaRadicadoRelacionRadicadoModel?> GetRadicadoAsync(
            string radicado,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
            => ConsultarRadicadoAccionAsync(radicado, defaultDbAlias, cancellationToken);

        public async Task<bool> RadicadoExistsAsync(
            string radicado,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            return await GetRadicadoAsync(radicado, defaultDbAlias, requestId, cancellationToken) != null;
        }

        public async Task<ConsultaPreviaRadicadoReferenciasEspecialesOrigenModel?> GetReferenciasEspecialesOrigenAsync(
            string radicado,
            long idPlantilla,
            string tipo,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoReferenciasEspecialesOrigenModel>(
                new QueryOptions
                {
                    TableName = "rad_gestion AS r",
                    RawSelect = string.Join(", ", new[]
                    {
                        "NULLIF(r.Destinatario_Externo_id_Dest_Ext, 0) AS IdTerceroExterno",
                        "NULLIF(r.Remit_Dest_Interno_id_Remit_Dest_Int, 0) AS IdRemitenteInterno"
                    }),
                    SubQuery = "WHERE r.System_Plantilla_Radicado_id_Plantilla = @idPlantilla AND r.Tipo_radicado_plantilla = @tipoCodigo AND r.Consecutivo_Rad = @radicado",
                    RawParameters = new Dictionary<string, object>
                    {
                        ["idPlantilla"] = idPlantilla,
                        ["tipoCodigo"] = tipo.Equals("saliente", StringComparison.OrdinalIgnoreCase) ? 2 : 1,
                        ["radicado"] = radicado
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                });

            cancellationToken.ThrowIfCancellationRequested();

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? result?.Message ?? "No fue posible consultar las referencias especiales del radicado.");
            }

            return result.Data?.FirstOrDefault();
        }

        public async Task<bool> TerceroExternoExistsAsync(
            long idTerceroExterno,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoReferenciaExisteRow>(
                new QueryOptions
                {
                    TableName = "destinatario_externo",
                    RawSelect = "1 AS Existe",
                    Filters = new Dictionary<string, object>
                    {
                        ["id_Dest_Ext"] = idTerceroExterno
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                });

            cancellationToken.ThrowIfCancellationRequested();

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? result?.Message ?? "No fue posible validar el tercero externo.");
            }

            return result.Data?.Any() == true;
        }

        /// <summary>Anexa el expediente acreditado únicamente al destino resuelto y conserva atomicidad con su vínculo.</summary>
        /// <param name="command">Comando interno con ambas identidades y alias preparados.</param>
        /// <param name="defaultDbAlias">Alias autenticado de los recursos de la operación.</param>
        /// <param name="requestId">Correlación conservada por compatibilidad con el contrato de repositorio.</param>
        /// <param name="cancellationToken">Cancelación antes y durante la persistencia.</param>
        /// <returns>Resultado compatible tras preview sin escrituras o confirmación transaccional completa.</returns>
        public Task<ConsultaPreviaRadicadoRelacionResult> AnexarExpedienteAsync(
            ConsultaPreviaRadicadoAnexarExpedienteCommand command,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
            => EjecutarAnexoDocumentalAsync(command, defaultDbAlias, cancellationToken);

        /// <summary>Agrega o sustituye relaciones del hijo completo bajo la transacción de revalidación.</summary>
        /// <param name="command">Comando interno con ambas identidades y alias preparados.</param>
        /// <param name="defaultDbAlias">Alias autenticado de los recursos de la operación.</param>
        /// <param name="requestId">Correlación conservada por compatibilidad con el contrato de repositorio.</param>
        /// <param name="cancellationToken">Cancelación antes y durante la persistencia.</param>
        /// <returns>Resultado compatible tras preview sin escrituras o confirmación transaccional completa.</returns>
        public Task<ConsultaPreviaRadicadoRelacionResult> RelacionarRadicadosAsync(
            ConsultaPreviaRadicadoRelacionCommand command,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
            => EjecutarRelacionDocumentalAsync(command, defaultDbAlias, cancellationToken);

        private sealed class ConsultaPreviaRadicadoCountRow
        {
            public int Total { get; set; }
        }

        private sealed class ConsultaPreviaRadicadoReferenciaExisteRow
        {
            public int Existe { get; set; }
        }
    }
}
