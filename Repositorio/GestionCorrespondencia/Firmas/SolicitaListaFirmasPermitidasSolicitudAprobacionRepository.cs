using MiApp.DTOs.DTOs.Common;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.Firmas
{
    public sealed class FirmaPermitidaSolicitudRow
    {
        public long Id { get; set; }
        public string? NombreRemitente { get; set; }
        public string? CargoRemite { get; set; }
    }

    public interface ISolicitaListaFirmasPermitidasSolicitudAprobacionRepository
    {
        Task<List<FirmaPermitidaSolicitudRow>> SolicitaListaFirmasPermitidasPorSolicitudAsync(
            long idSolicitudAprobacion,
            string defaultDbAlias);
    }

    public sealed class SolicitaListaFirmasPermitidasSolicitudAprobacionRepository : ISolicitaListaFirmasPermitidasSolicitudAprobacionRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<SolicitaListaFirmasPermitidasSolicitudAprobacionRepository> _logger;

        public SolicitaListaFirmasPermitidasSolicitudAprobacionRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<SolicitaListaFirmasPermitidasSolicitudAprobacionRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
        }

        public async Task<List<FirmaPermitidaSolicitudRow>> SolicitaListaFirmasPermitidasPorSolicitudAsync(
            long idSolicitudAprobacion,
            string defaultDbAlias)
        {
            var queryOptions = new QueryOptions
            {
                TableName = "ra_cd_usuarios_solicitudes_aprobacion",
                Columns =
                [
                    "ra_cd_usuarios_solicitudes_aprobacion.Remit_Dest_Interno_id_remit_dest_Int AS Id",
                    "rdi.Nombre_Remitente AS NombreRemitente",
                    "rdi.Cargo_Remite AS CargoRemite"
                ],
                Joins =
                [
                    "INNER JOIN remit_dest_interno AS rdi ON rdi.id_Remit_Dest_Int = ra_cd_usuarios_solicitudes_aprobacion.Remit_Dest_Interno_id_remit_dest_Int"
                ],
                Filters = new Dictionary<string, object>
                {
                    { "RA_CD_SOLICITUDES_APROBACION_ID_SOLICITUDES_APROBACION", idSolicitudAprobacion },
                    { "ESTADO_AUTORIZACION_FIRMA", 1 }
                },
                OrderByFields =
                [
                    new OrderByField { Column = "rdi.Nombre_Remitente", Direction = "ASC" }
                ],
                Limit = 100,
                DefaultAlias = defaultDbAlias
            };

            var queryResult = await _dapperCrudEngine.GetAllAsync<FirmaPermitidaSolicitudRow>(queryOptions);
            if (!queryResult.Success || queryResult.Data == null)
            {
                _logger.LogWarning(
                    "SolicitaListaFirmasPermitidasPorSolicitudAsync: query without data idSolicitudAprobacion={IdSolicitudAprobacion} alias={Alias} message={Message}",
                    idSolicitudAprobacion,
                    defaultDbAlias,
                    queryResult.Message);
                return [];
            }

            return queryResult.Data.ToList();
        }
    }
}
