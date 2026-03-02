
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Radicacion.Tramite;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.TipoTramite;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRaRestriRelacionTramiteR
    {
        Task<AppResponses<CDeRelacionEstadoRetriccionD>>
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

        public async Task<AppResponses<CDeRelacionEstadoRetriccionD>>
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
                // Sin registros → YES + data = null (convención)
                // -------------------------------------------------
                if (resultado.Data == null || !resultado.Data.Any())
                {
                    return new AppResponses<CDeRelacionEstadoRetriccionD>
                    {
                        success = true,
                        message = "YES",
                        errors = [],
                        data = 
                            new CDeRelacionEstadoRetriccionD
                            {
                                 DescripcionTipo="",
                                  IdTipoRestriccion=0,
                                   IdRestriTipoDestInterno=0,
                                    ModuloRadicacionInterna=0,
                                     MoluloRadicacion=0,
                                     ModuloRadicacionSimple=0
                            }
                         
                    };
                }

                // SingleValue
                return new AppResponses<CDeRelacionEstadoRetriccionD>
                {
                    success = true,
                    message = "YES",
                    errors = [],
                    data = resultado.Data.First()
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<CDeRelacionEstadoRetriccionD>
                {
                    success = false,
                    message = "Error inesperado consultando restricciones " + ex.Message ,
                    errors = new[] { 
                        new AppError { 
                            Field="",
                            Message=ex.Message,
                            Type="Exception"
                        }
                    } ,
                    data = null,
                };
            }
        }
    }
}
