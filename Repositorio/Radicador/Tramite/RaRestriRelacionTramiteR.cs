
using MiApp.DTOs.DTOs.Radicacion.Tramite;
using MiApp.Models.Models.Radicacion.TipoTramite;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRaRestriRelacionTramiteR
    {
        Task<AppResponse<CDeRelacionEstadoRetriccionD>>
            SolicitaEstructuraRelacionTipoRestriccion(
                int IdTipoTramite,
                string defaultDbAlias);
    }
    public class RaRestriRelacionTramiteR : IRaRestriRelacionTramiteR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public RaRestriRelacionTramiteR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        public async Task<AppResponse<CDeRelacionEstadoRetriccionD>>
            SolicitaEstructuraRelacionTipoRestriccion(
                int IdTipoTramite,
                string defaultDbAlias)
        {
            var resultado = new QueryResult<CDeRelacionEstadoRetriccionD>();

            try
            {
                // -------------------------------------------------
                // Construcción de QueryOptions
                // -------------------------------------------------
                var queryOptions = new QueryOptions
                {
                    TableName = "ra_restri_relacion_tramite rrr",
                    DefaultAlias = defaultDbAlias,
                    Limit = 1,
                    Columns = new List<string>
                    {
                        "rrdt.IdRestriTipoDestInterno",
                        "rrt.IdTipoRestriccion",
                        "rrdt.DescripcionRestricion",
                        "rrdt.MoluloRadicacion",
                        "rrdt.ModuloRadicacionSimple",
                        "rrdt.ModuloRadicacionInterna"
                    },
                    Joins = new List<string>
                    {
                        "INNER JOIN ra_restri_dest_interno rrdt " +
                        "ON rrr.ra_restri_dest_interno_IdRestriTipoDestInterno = rrdt.IdRestriTipoDestInterno",

                        "INNER JOIN ra_restri_tipo_dest_interno rrt " +
                        "ON rrt.IdRestricionTipoDstInterno = rrdt.ra_restri_tipo_dest_interno_IdRestricionTipoDstInterno"
                    },
                    Filters = new Dictionary<string, object>
                    {
                        { "rrr.tipo_doc_entrante_id_Tipo_Doc_Entrante", IdTipoTramite }
                    }
                };

                // -------------------------------------------------
                // Ejecución DAPER
                // -------------------------------------------------
                resultado = await _DaperCrudEngine
                    .GetAllAsync<CDeRelacionEstadoRetriccionD>(queryOptions);

                // -------------------------------------------------
                // Sin registros → YES + Data = null (convención)
                // -------------------------------------------------
                if (resultado.Data == null || resultado.Data.Any())
                {
                    return new AppResponse<CDeRelacionEstadoRetriccionD>
                    {
                        Success = true,
                        Message = "YES",
                        ErrorMessage = "",
                        Data = null
                    };
                }

                // SingleValue
                return new AppResponse<CDeRelacionEstadoRetriccionD>
                {
                    Success = true,
                    Message = "YES",
                    ErrorMessage = "",
                    Data = resultado.Data.First()
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<CDeRelacionEstadoRetriccionD>
                {
                    Success = false,
                    Message = "Error consultando restricciones",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultado,
                        0,
                        0,
                        "RestriccionR.SolicitaEstructuraRelacionTipoRestriccion",
                        ""
                    )
                };
            }
        }
    }
}
