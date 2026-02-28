using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IListaDiasFeriadosTramiteRepository
    {
        /// <summary>
        /// Consulta la lista de fechas feriadas activas del sistema.
        /// </summary>
        /// <param name="defaultDbAlias">Alias de conexion a la base de datos.</param>
        /// <returns>Respuesta estandar AppResponses con fechas en formato yyyy-MM-dd.</returns>
        Task<AppResponses<List<string>>> SolicitaListaDiasFeriados(string defaultDbAlias);
    }

    public sealed class ListaDiasFeriadosTramiteRepository : IListaDiasFeriadosTramiteRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public ListaDiasFeriadosTramiteRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <summary>
        /// Ejecuta una consulta parametrizada en rea_001_feriados para obtener fechas activas.
        /// </summary>
        /// <param name="defaultDbAlias">Alias de conexion a la base de datos.</param>
        /// <returns>AppResponses con las fechas de feriados en formato yyyy-MM-dd.</returns>
        public async Task<AppResponses<List<string>>> SolicitaListaDiasFeriados(string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return new AppResponses<List<string>>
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
                    data = []
                };
            }

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "rea_001_feriados rf",
                    Columns = new List<string>
                    {
                        "rf.FECHA_FERIADO AS FechaFeriado"
                    },
                    Filters = new Dictionary<string, object>
                    {
                        { "rf.ESTADO_DIA", 1 }
                    },
                    DefaultAlias = defaultDbAlias,
                    OrderByFields =
                    [
                        new OrderByField
                        {
                            Column = "rf.FECHA_FERIADO",
                            Direction = "ASC"
                        }
                    ]
                };

                var result = await _dapperCrudEngine.GetAllAsync<ListaDiasFeriadosRow>(queryOptions);

                if (result == null || !result.Success)
                {
                    return new AppResponses<List<string>>
                    {
                        success = false,
                        message = "Error consultando dias feriados",
                        errors =
                        [
                            new AppError
                            {
                                Field = "IdTipoTramite",
                                Message = result?.Message ?? "Error de consulta",
                                Type = "Exception"
                            }
                        ],
                        data = []
                    };
                }

                var rows = result.Data?.ToList() ?? [];
                if (rows.Count == 0)
                {
                    return new AppResponses<List<string>>
                    {
                        success = true,
                        message = "Sin resultados",
                        errors = [],
                        data = []
                    };
                }

                var fechas = rows
                    .Where(r => r.FechaFeriado.HasValue)
                    .Select(r => r.FechaFeriado!.Value.ToString("yyyy-MM-dd"))
                    .ToList();

                return new AppResponses<List<string>>
                {
                    success = true,
                    message = "OK",
                    errors = [],
                    data = fechas
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<string>>
                {
                    success = false,
                    message = "Error al consultar dias feriados",
                    errors =
                    [
                        new AppError
                        {
                            Field = "IdTipoTramite",
                            Message = ex.Message,
                            Type = "Exception"
                        }
                    ],
                    data = []
                };
            }
        }
    }

    public sealed class ListaDiasFeriadosRow
    {
        public DateTime? FechaFeriado { get; set; }
    }
}
