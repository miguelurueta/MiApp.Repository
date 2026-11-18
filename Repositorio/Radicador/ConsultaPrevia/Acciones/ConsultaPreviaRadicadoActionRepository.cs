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

        /// <summary>Consulta referencias desde la fila acreditada y el mapeo semántico del escritor; conserva el nombre por compatibilidad del contrato interno.</summary>
        /// <param name="radicado">Consecutivo completo del origen.</param>
        /// <param name="idPlantilla">Plantilla que debe coincidir con la identidad resuelta.</param>
        /// <param name="tipo">Dirección compatible de origen y destino.</param>
        /// <param name="defaultDbAlias">Alias del contexto autenticado.</param>
        /// <param name="requestId">Correlación del recorrido; no participa en el SQL.</param>
        /// <param name="cancellationToken">Cancelación entre lecturas del motor existente.</param>
        /// <returns>Contexto interno acreditado o nulo por ausencia en el índice; fallos con causa preservada.</returns>
        Task<ConsultaPreviaRadicadoReferenciasEspecialesOrigenModel?> GetReferenciasEspecialesOrigenAsync(
            string radicado,
            long idPlantilla,
            string tipo,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        /// <summary>Valida existencia externa en su propio catálogo, conservando el nombre por compatibilidad del contrato interno.</summary>
        /// <param name="idTerceroExterno">ID atribuido al rol externo por el documento.</param>
        /// <param name="defaultDbAlias">Alias autenticado del catálogo.</param>
        /// <param name="requestId">Correlación interna, sin valor en los filtros.</param>
        /// <param name="cancellationToken">Cancelación antes y después del motor sin token.</param>
        /// <returns>Existencia por éxito de consulta; un fallo técnico no se transforma en ausencia.</returns>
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

        /// <summary>Consulta referencias desde la fila acreditada y el mapeo semántico del escritor; conserva el nombre por compatibilidad del contrato interno.</summary>
        /// <param name="radicado">Consecutivo completo del origen.</param>
        /// <param name="idPlantilla">Plantilla que debe coincidir con la identidad resuelta.</param>
        /// <param name="tipo">Dirección compatible de origen y destino.</param>
        /// <param name="defaultDbAlias">Alias del contexto autenticado.</param>
        /// <param name="requestId">Correlación del recorrido; no participa en el SQL.</param>
        /// <param name="cancellationToken">Cancelación entre lecturas del motor existente.</param>
        /// <returns>Contexto interno acreditado o nulo por ausencia en el índice; fallos con causa preservada.</returns>
        public Task<ConsultaPreviaRadicadoReferenciasEspecialesOrigenModel?> GetReferenciasEspecialesOrigenAsync(
            string radicado, long idPlantilla, string tipo, string defaultDbAlias, string requestId, CancellationToken cancellationToken)
            => ConsultarReferenciasCopiaAsync(radicado, idPlantilla, tipo, defaultDbAlias, cancellationToken);

        /// <summary>Valida existencia externa en su propio catálogo, conservando el nombre por compatibilidad del contrato interno.</summary>
        /// <param name="idTerceroExterno">ID atribuido al rol externo por el documento.</param>
        /// <param name="defaultDbAlias">Alias autenticado del catálogo.</param>
        /// <param name="requestId">Correlación interna, sin valor en los filtros.</param>
        /// <param name="cancellationToken">Cancelación antes y después del motor sin token.</param>
        /// <returns>Existencia por éxito de consulta; un fallo técnico no se transforma en ausencia.</returns>
        public Task<bool> TerceroExternoExistsAsync(
            long idTerceroExterno, string defaultDbAlias, string requestId, CancellationToken cancellationToken)
            => ConsultarExistenciaExternaCopiaAsync(idTerceroExterno, defaultDbAlias, cancellationToken);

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
