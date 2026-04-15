using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestionCorrespondencia;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia
{
    /// <summary>
    /// Repository para consultar ra_respuesta_radicado filtrando por ID_TAREA_WF.
    /// </summary>
    public interface ISolicitaEstructuraRespuestaIdTareaRepository
    {
        Task<AppResponses<List<RaRespuestaRadicado>>> SolicitaEstructuraRespuestaIdTareaAsync(long idTareaWf, string defaultDbAlias);
    }

    public sealed class SolicitaEstructuraRespuestaIdTareaRepository : ISolicitaEstructuraRespuestaIdTareaRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public SolicitaEstructuraRespuestaIdTareaRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponses<List<RaRespuestaRadicado>>> SolicitaEstructuraRespuestaIdTareaAsync(long idTareaWf, string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (idTareaWf <= 0)
                {
                    return Validation("idTareaWf", "IdTareaWf requerido");
                }

                var queryOptions = new QueryOptions
                {
                    TableName = "ra_respuesta_radicado",
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_TAREA_WF"] = idTareaWf
                    },
                    DefaultAlias = defaultDbAlias.Trim()
                };

                var queryResult = await _dapperCrudEngine.GetAllAsync<RaRespuestaRadicado>(queryOptions);
                if (queryResult == null || !queryResult.Success)
                {
                    return new AppResponses<List<RaRespuestaRadicado>>
                    {
                        success = false,
                        message = "Error consultando ra_respuesta_radicado: " + (queryResult?.Message ?? "Sin respuesta de base de datos"),
                        data = [],
                        errors =
                        [
                            new AppError
                            {
                                Type = "Solicitud",
                                Field = "defaultDbAlias",
                                Message = queryResult?.Message ?? "Sin respuesta de base de datos"
                            }
                        ]
                    };
                }

                var rows = queryResult.Data?.ToList() ?? [];
                if (rows.Count == 0)
                {
                    return new AppResponses<List<RaRespuestaRadicado>>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = [],
                        errors = []
                    };
                }

                return new AppResponses<List<RaRespuestaRadicado>>
                {
                    success = true,
                    message = "YES",
                    data = rows,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<RaRespuestaRadicado>>
                {
                    success = false,
                    message = "Inconsistencia general al consultar ra_respuesta_radicado " + ex.Message,
                    data = [],
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "defaultDbAlias",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static AppResponses<List<RaRespuestaRadicado>> Validation(string field, string message)
        {
            return new AppResponses<List<RaRespuestaRadicado>>
            {
                success = false,
                message = message,
                data = [],
                errors =
                [
                    new AppError
                    {
                        Type = "Validation",
                        Field = field,
                        Message = message
                    }
                ]
            };
        }
    }
}
