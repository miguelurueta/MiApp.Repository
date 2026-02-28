using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface ITotalDiasVencimientoTramiteRepository
    {
        /// <summary>
        /// Consulta la cantidad total de dias vencidos para un tramite y plantilla.
        /// </summary>
        /// <param name="idPlantilla">Identificacion de la plantilla de radicado.</param>
        /// <param name="idTipoTramite">Identificacion del tipo de tramite.</param>
        /// <param name="defaultDbAlias">Alias de conexion a la base de datos.</param>
        /// <returns>Respuesta estandar AppResponses con el total de dias vencidos.</returns>
        Task<AppResponses<int>> SolicitaTotalDiasVencimientoTramite(int idPlantilla, int idTipoTramite, string defaultDbAlias);
    }

    public sealed class TotalDiasVencimientoTramiteRepository : ITotalDiasVencimientoTramiteRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public TotalDiasVencimientoTramiteRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <summary>
        /// Ejecuta una consulta parametrizada en tipo_doc_entrante por plantilla y tipo de tramite.
        /// </summary>
        /// <param name="idPlantilla">Identificacion de la plantilla de radicado.</param>
        /// <param name="idTipoTramite">Identificacion del tipo de tramite.</param>
        /// <param name="defaultDbAlias">Alias de conexion a la base de datos.</param>
        /// <returns>AppResponses con el numero de dias vencidos.</returns>
        public async Task<AppResponses<int>> SolicitaTotalDiasVencimientoTramite(int idPlantilla, int idTipoTramite, string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return new AppResponses<int>
                {
                    success = false,
                    message = "DefaultDbAlias requerido",
                    errors =
                    [
                        new AppError
                        {
                            Field = "defaultDbAlias",
                            Message = "DefaultDbAlias requerido",
                            Type = "Validation"
                        }
                    ],
                    data = 0
                };
            }

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "tipo_doc_entrante tde",
                    Columns = new List<string>
                    {
                        "tde.numero_dias_vence AS NumeroDiasVence"
                    },
                    Filters = new Dictionary<string, object>
                    {
                        { "tde.id_Tipo_Doc_Entrante", idTipoTramite },
                        { "tde.system_plantilla_radicado_id_plantilla", idPlantilla }
                    },
                    DefaultAlias = defaultDbAlias,
                    Limit = 1
                };

                var result = await _dapperCrudEngine.GetAllAsync<TotalDiasVencimientoTramiteRow>(queryOptions);

                if (result == null || !result.Success)
                {
                    return new AppResponses<int>
                    {
                        success = false,
                        message = "Error consultando dias vencidos del tramite",
                        errors = new[]
                        {
                            new AppError
                            {
                                Field = "IdTipoTramite",
                                Message = result?.Message ?? "Error de consulta",
                                Type = "Exception"
                            }
                        },
                        data = 0
                    };
                }

                var row = result.Data?.FirstOrDefault();
                if (row == null)
                {
                    return new AppResponses<int>
                    {
                        success = true,
                        message = "Sin resultados",
                        errors = [],
                        data = 0
                    };
                }

                return new AppResponses<int>
                {
                    success = true,
                    message = "OK",
                    errors = [],
                    data = row.NumeroDiasVence ?? 0
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<int>
                {
                    success = false,
                    message = "Error al consultar dias vencidos del tramite",
                    errors = new[]
                    {
                        new AppError
                        {
                            Field = "IdTipoTramite",
                            Message = ex.Message,
                            Type = "Exception"
                        }
                    },
                    data = 0
                };
            }
        }
    }

    public sealed class TotalDiasVencimientoTramiteRow
    {
        public int? NumeroDiasVence { get; set; }
    }
}
