using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.Firmas
{
    public interface ISolicitaListaFirmasAutorizadasDocumentoRepository
    {
        Task<List<FirmaPermitidaSolicitudRow>> SolicitaListaFirmasAutorizadasDocumentoAsync(
            long idUsuarioAutorizado,
            string defaultDbAlias);
    }

    public sealed class SolicitaListaFirmasAutorizadasDocumentoRepository : ISolicitaListaFirmasAutorizadasDocumentoRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<SolicitaListaFirmasAutorizadasDocumentoRepository> _logger;

        public SolicitaListaFirmasAutorizadasDocumentoRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<SolicitaListaFirmasAutorizadasDocumentoRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
        }

        public async Task<List<FirmaPermitidaSolicitudRow>> SolicitaListaFirmasAutorizadasDocumentoAsync(
            long idUsuarioAutorizado,
            string defaultDbAlias)
        {
            var queryOptions = new QueryOptions
            {
                TableName = "ra_ra_realcion_firmas_autorizadas",
                Columns =
                [
                    "rrr.remit_dest_interno_id_Remit_Dest_Int AS Id",
                    "rdi.Nombre_Remitente AS NombreRemitente",
                    "rdi.Cargo_Remite AS CargoRemite"
                ],
                Joins =
                [
                    "INNER JOIN remit_dest_interno AS rdi ON rdi.id_Remit_Dest_Int = rrr.remit_dest_interno_id_Remit_Dest_Int"
                ],
                Filters = new Dictionary<string, object>
                {
                    { "rrr.id_usuario_autorizado", idUsuarioAutorizado },
                    { "rdi.Estado_Usuario", 1 }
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
                    "SolicitaListaFirmasAutorizadasDocumentoAsync: query without data idUsuarioAutorizado={IdUsuarioAutorizado} alias={Alias} message={Message}",
                    idUsuarioAutorizado,
                    defaultDbAlias,
                    queryResult.Message);
                return [];
            }

            return queryResult.Data.ToList();
        }
    }
}
