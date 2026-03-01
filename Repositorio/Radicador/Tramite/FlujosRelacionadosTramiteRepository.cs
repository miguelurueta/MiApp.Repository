using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;
using System;
using System.Collections.Generic;
using System.Text;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IFlujosRelacionadosTramiteRepository
    {
        Task<AppResponses<List<RaRelacionTramiteFlujoWokflow>>> SolicitaListaflujosRelacionadosTramite(string defaultDbAlias, int idTipoDocEntrante);
    }

    public class FlujosRelacionadosTramiteRepository : IFlujosRelacionadosTramiteRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public FlujosRelacionadosTramiteRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }
        /// <summary>
        /// Retrieves a list of workflow flows related to a specific incoming document type.
        /// 2026-02-19
        /// </summary>
        /// <param name="defaultDbAlias">The alias of the default database connection to use for the query. Cannot be null or empty.</param>
        /// <param name="idTipoDocEntrante">The identifier of the incoming document type for which related workflow flows are requested.</param>
        /// <returns>A task that represents the asynchronous operation. The task result contains an AppResponses object with a
        /// list of RaRelacionTramiteFlujoWokflow instances representing the related workflow flows. If no related flows
        /// are found or an error occurs, the list will be empty and the response will indicate failure.</returns>
        public async Task<AppResponses<List<RaRelacionTramiteFlujoWokflow>>> SolicitaListaflujosRelacionadosTramite(string defaultDbAlias, int idTipoDocEntrante)
        {
            try
            {
                var options = new QueryOptions
                {
                    TableName = "ra_relacion_tramite_flujo_wokflow AS rt",
                    Columns = new List<string>
                {
                    "rt.ID_RELACION_TRAMITE",
                    "rt.system_plantilla_radicado_id_Plantilla",
                    "rt.tipo_doc_entrante_id_Tipo_Doc_Entrante",
                    "rt.ID_WF_FLUJO_TRABAJO",
                    "rt.ESTADO_RELACION",
                    "rt.NOMBRE_FLUJO_TRABAJO"
                },
                    Filters = new Dictionary<string, object>
                {
                    { "rt.tipo_doc_entrante_id_Tipo_Doc_Entrante", idTipoDocEntrante },
                    { "rt.ESTADO_RELACION", 1 }
                },
                    DefaultAlias = defaultDbAlias,
                    OrderByFields = new List<OrderByField> { new OrderByField {  Column = "rt.NOMBRE_FLUJO_TRABAJO", Direction = "asc" } }
                };

                var resultado = await _dapperCrudEngine.GetAllAsync<RaRelacionTramiteFlujoWokflow>(options);

                if (resultado == null || !resultado.Success || resultado.Data == null)
                {
                    return new AppResponses<List<RaRelacionTramiteFlujoWokflow>>
                    {
                        success = false,
                        message = "Error al consultar flujos relacionados",
                        errors = new[] {
                            new AppError {
                                Field="tipo_doc_entrante_id_Tipo_Doc_Entrante",
                                Message=resultado?.Message ?? "Error consultando flujos relacionados al tipo " + idTipoDocEntrante,
                                Type="Solicitud"
                            }
                        } ,
                        data = new List<RaRelacionTramiteFlujoWokflow>()
                    };
                }

                return new AppResponses<List<RaRelacionTramiteFlujoWokflow>>
                {
                    success = true,
                    message = "OK",
                    data = resultado.Data.ToList(),
                    errors = new[] {
                            new AppError {
                                Field="tipo_doc_entrante_id_Tipo_Doc_Entrante",
                                Message= "OK" ,
                                Type="Solicitud"
                            }
                        }
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<RaRelacionTramiteFlujoWokflow>>
                {
                    success = false,
                    message = "Error inesperado al obtener flujos relacionados : " + ex.Message,
                    errors = new[] {
                            new AppError {
                                Field="tipo_doc_entrante_id_Tipo_Doc_Entrante",
                                Message=ex.Message ?? "Error consultando flujos relacionados al tipo " + idTipoDocEntrante,
                                Type="Solicitud"
                            }
                        },
                    data = new List<RaRelacionTramiteFlujoWokflow>()
                };
            }
        }
    }

}
