using Dapper;
using MiApp.DTOs.DTOs.Common;
using MiApp.Repository.Repositorio.DataAccess;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestorDocumental.TipologiasDocumentales
{
    public interface ISolicitaListaTipologiasDocumentalesRepository
    {
        Task<List<ResponseDropdownDto>> SolicitaPorProduccionExpedienteAsync(long idExpediente, string defaultDbAlias, string requestId);
        Task<List<ResponseDropdownDto>> SolicitaPorRadicacionTramiteAsync(long idTipoTramite, bool esEntrante, string defaultDbAlias, string requestId);
        Task<List<ResponseDropdownDto>> SolicitaPorWorkflowTramiteAsync(long idTipoTramite, bool esEntrante, string defaultDbAlias, string requestId);
        Task<List<ResponseDropdownDto>> SolicitaPorSerieAsync(long idSerie, string defaultDbAlias, string requestId);
        Task<List<ResponseDropdownDto>> SolicitaPorSubSerieAsync(long idSubSerie, string defaultDbAlias, string requestId);
    }

    public sealed class SolicitaListaTipologiasDocumentalesRepository : ISolicitaListaTipologiasDocumentalesRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;
        private readonly ILogger<SolicitaListaTipologiasDocumentalesRepository> _logger;

        public SolicitaListaTipologiasDocumentalesRepository(
            IDbConnectionFactory connectionFactory,
            ILogger<SolicitaListaTipologiasDocumentalesRepository> logger)
        {
            _connectionFactory = connectionFactory;
            _logger = logger;
        }

        public async Task<List<ResponseDropdownDto>> SolicitaPorProduccionExpedienteAsync(
            long idExpediente,
            string defaultDbAlias,
            string requestId)
        {
            var expediente = await ObtenerEstructuraExpedienteAsync(idExpediente, defaultDbAlias, requestId);
            if (expediente == null)
            {
                return [];
            }

            return expediente.CodigoSubSerie.HasValue && expediente.CodigoSubSerie.Value > 0
                ? await SolicitaPorSubSerieAsync(expediente.CodigoSubSerie.Value, defaultDbAlias, requestId)
                : await SolicitaPorSerieAsync(expediente.CodigoSerie, defaultDbAlias, requestId);
        }

        public Task<List<ResponseDropdownDto>> SolicitaPorRadicacionTramiteAsync(
            long idTipoTramite,
            bool esEntrante,
            string defaultDbAlias,
            string requestId)
        {
            return SolicitaPorTramiteAsync(idTipoTramite, esEntrante, defaultDbAlias, requestId, "RADICACION");
        }

        public Task<List<ResponseDropdownDto>> SolicitaPorWorkflowTramiteAsync(
            long idTipoTramite,
            bool esEntrante,
            string defaultDbAlias,
            string requestId)
        {
            return SolicitaPorTramiteAsync(idTipoTramite, esEntrante, defaultDbAlias, requestId, "WORKFLOW");
        }

        public async Task<List<ResponseDropdownDto>> SolicitaPorSerieAsync(
            long idSerie,
            string defaultDbAlias,
            string requestId)
        {
            const string sql = """
                SELECT DISTINCT
                    tds.Id_Tipo_Doc_Series AS Id,
                    tds.Descripcion_Documento AS Descripcion
                FROM tipo_doc_series tds
                WHERE (tds.Series_Documentales_Id_Series = @idSerie
                       AND tds.Estado_Tipo = 1
                       AND tds.sub_serie_id_serie IS NULL)
                   OR tds.tipo_doc_trasversal = 1
                ORDER BY tds.Descripcion_Documento;
                """;

            // tipo_doc_trasversal = 1 agrega tipologias transversales sin romper la precedencia del filtro principal; por eso la condicion principal va entre parentesis.
            return await ExecuteDropdownQueryAsync(sql, new { idSerie }, defaultDbAlias, requestId, "TRD_SERIE");
        }

        public async Task<List<ResponseDropdownDto>> SolicitaPorSubSerieAsync(
            long idSubSerie,
            string defaultDbAlias,
            string requestId)
        {
            const string sql = """
                SELECT DISTINCT
                    tds.Id_Tipo_Doc_Series AS Id,
                    tds.Descripcion_Documento AS Descripcion
                FROM tipo_doc_series tds
                WHERE (tds.sub_serie_id_serie = @idSubSerie AND tds.Estado_Tipo = 1)
                   OR tds.tipo_doc_trasversal = 1
                ORDER BY tds.Descripcion_Documento;
                """;

            // tipo_doc_trasversal = 1 agrega tipologias transversales sin romper la precedencia del filtro principal; por eso la condicion principal va entre parentesis.
            return await ExecuteDropdownQueryAsync(sql, new { idSubSerie }, defaultDbAlias, requestId, "TRD_SUBSERIE");
        }

        private async Task<List<ResponseDropdownDto>> SolicitaPorTramiteAsync(
            long idTipoTramite,
            bool esEntrante,
            string defaultDbAlias,
            string requestId,
            string contexto)
        {
            var column = esEntrante
                ? "rdt.tipo_doc_entrante_id_Tipo_Doc_Entrante"
                : "rdt.tipo_doc_saliente_id_Tip_Doc_Saliente";

            var sql = $"""
                SELECT DISTINCT
                    tds.Id_Tipo_Doc_Series AS Id,
                    tds.Descripcion_Documento AS Descripcion
                FROM ra_dig_tipos_docum_lista_chequeo rdt
                INNER JOIN tipo_doc_series tds
                    ON tds.Id_Tipo_Doc_Series = rdt.tipo_doc_series_Id_Tipo_Doc_Series
                WHERE {column} = @idTipoTramite
                ORDER BY tds.Descripcion_Documento;
                """;

            // ra_dig_tipos_docum_lista_chequeo solo filtra aplicabilidad del tramite; el ID de salida siempre sale de tipo_doc_series.Id_Tipo_Doc_Series.
            return await ExecuteDropdownQueryAsync(sql, new { idTipoTramite }, defaultDbAlias, requestId, contexto);
        }

        private async Task<ExpedienteTrdRow?> ObtenerEstructuraExpedienteAsync(
            long idExpediente,
            string defaultDbAlias,
            string requestId)
        {
            const string sql = """
                SELECT
                    CODIGO_SERIE_TRD AS CodigoSerie,
                    CODIGO_SUB_SERIE_TRD AS CodigoSubSerie
                FROM expediente_archivo
                WHERE ID_EXPEDIENTE = @idExpediente
                LIMIT 1;
                """;

            using var connection = await _connectionFactory.GetOpenConnectionAsync(defaultDbAlias);
            var row = await connection.QueryFirstOrDefaultAsync<ExpedienteTrdRow>(sql, new { idExpediente });

            _logger.LogInformation(
                "TipologiasDocumentales repository expediente query requestId={RequestId} contexto={Contexto} alias={Alias} found={Found}",
                requestId,
                "PRODUCCION",
                defaultDbAlias,
                row != null);

            return row;
        }

        private async Task<List<ResponseDropdownDto>> ExecuteDropdownQueryAsync(
            string sql,
            object parameters,
            string defaultDbAlias,
            string requestId,
            string contexto)
        {
            using var connection = await _connectionFactory.GetOpenConnectionAsync(defaultDbAlias);
            var rows = (await connection.QueryAsync<ResponseDropdownDto>(sql, parameters)).ToList();

            _logger.LogInformation(
                "TipologiasDocumentales repository query requestId={RequestId} contexto={Contexto} alias={Alias} rows={Rows}",
                requestId,
                contexto,
                defaultDbAlias,
                rows.Count);

            return rows;
        }

        private sealed class ExpedienteTrdRow
        {
            public long CodigoSerie { get; init; }
            public long? CodigoSubSerie { get; init; }
        }
    }
}
