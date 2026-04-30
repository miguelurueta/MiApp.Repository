using MiApp.DTOs.DTOs.Common;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.TiposRespuesta
{
    public interface ISolicitaListaTiposRespuestaRepository
    {
        Task<List<ResponseDropdownDto>> SolicitaListaTiposRespuestaAsync(string defaultDbAlias);
    }

    public sealed class SolicitaListaTiposRespuestaRepository : ISolicitaListaTiposRespuestaRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<SolicitaListaTiposRespuestaRepository> _logger;

        public SolicitaListaTiposRespuestaRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<SolicitaListaTiposRespuestaRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
        }

        public async Task<List<ResponseDropdownDto>> SolicitaListaTiposRespuestaAsync(string defaultDbAlias)
        {
            var queryOptions = new QueryOptions
            {
                TableName = "ra_tipo_respuesta",
                Columns =
                [
                    "id_tipo_respuesta AS Id",
                    "descripcion_tipo_respuesta AS Descripcion"
                ],
                Filters = new Dictionary<string, object>
                {
                    { "estado", 1 }
                },
                OrderByFields =
                [
                    new OrderByField { Column = "orden", Direction = "ASC" }
                ],
                Limit = 500,
                DefaultAlias = defaultDbAlias
            };

            var queryResult = await _dapperCrudEngine.GetAllAsync<ResponseDropdownDto>(queryOptions);
            if (!queryResult.Success || queryResult.Data == null)
            {
                _logger.LogWarning(
                    "SolicitaListaTiposRespuestaAsync: query without data alias={Alias} message={Message}",
                    defaultDbAlias,
                    queryResult.Message);
                return [];
            }

            return queryResult.Data.ToList();
        }
    }
}
