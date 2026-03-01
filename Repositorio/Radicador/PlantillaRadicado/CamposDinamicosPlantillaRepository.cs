using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.General;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;


namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado
{
    public interface ICamposDinamicosPlantillaRepository
    {
         Task<AppResponses<List<ReturnAutoComplete>>> SolicitaAutoCompleteCampos(ParameterAutoComplete parameterAutoComplete);
    }
    public class CamposDinamicosPlantillaRepository: ICamposDinamicosPlantillaRepository
    {
        private IDapperCrudEngine _DaperCrudEngine;
        public CamposDinamicosPlantillaRepository(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        public async Task<AppResponses<List<ReturnAutoComplete>>> SolicitaAutoCompleteCampos(
        ParameterAutoComplete parameterAutoComplete
)
        {
            try
            {
                // ---------------------------------------------------------
                // QueryOptions
                // ---------------------------------------------------------
                var queryOptions = new QueryOptions
                {
                    TableName = parameterAutoComplete.tbl_control,
                    Columns = new List<string> { parameterAutoComplete.name_campo },
                    UseLikeOperator = true,
                    Limit = 50,
                    DefaultAlias = parameterAutoComplete.defaultDbAlias,
                    Filters = new Dictionary<string, object>
            {
                { parameterAutoComplete.name_campo, parameterAutoComplete.TextoBuscado }
            },
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField
                {
                    Column = parameterAutoComplete.name_campo,
                    Direction = "DESC"
                }
            }
                };

                // ---------------------------------------------------------
                // Consulta
                // ---------------------------------------------------------
                var rest = await _DaperCrudEngine.GetAllAsync<object>(queryOptions);

                // ---------------------------------------------------------
                // Error engine
                // ---------------------------------------------------------
                if (rest == null || !rest.Success)
                {
                    return new AppResponses<List<ReturnAutoComplete>>
                    {
                        success = false,
                        message = "Error ejecutando autocomplete",
                        data = new List<ReturnAutoComplete>(),
                        errors = new[]
                        {
                    new AppError
                    {
                        Type = "Technical",
                        Message = rest?.Message ?? "Respuesta nula del motor Dapper"
                    }
                },
                        meta = null
                    };
                }

                // ---------------------------------------------------------
                // Sin resultados
                // ---------------------------------------------------------
                if (rest.Data == null || !rest.Data.Any())
                {
                    return new AppResponses<List<ReturnAutoComplete>>
                    {
                        success = true,
                        message = "NO_DATA",
                        data = new List<ReturnAutoComplete>(),
                        meta = null
                    };
                }

                // ---------------------------------------------------------
                // Mapping seguro
                // ---------------------------------------------------------
                var mappedList = rest.Data
                    .Select(x =>
                    {
                        string valor = string.Empty;

                        if (x is IDictionary<string, object> rowDict)
                        {
                            if (rowDict.TryGetValue(parameterAutoComplete.name_campo, out var raw) && raw != null)
                                valor = raw.ToString() ?? string.Empty;
                        }

                        return new ReturnAutoComplete { texValue = valor };
                    })
                    .Where(x => !string.IsNullOrWhiteSpace(x.texValue))
                    .GroupBy(x => x.texValue)
                    .Select(g => g.First())
                    .ToList();

                // ---------------------------------------------------------
                // Respuesta final
                // ---------------------------------------------------------
                return new AppResponses<List<ReturnAutoComplete>>
                {
                    success = true,
                    message = "OK",
                    data = mappedList,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<ReturnAutoComplete>>
                {
                    success = false,
                    message = "Error en Autocomplete Campo",
                    data = new List<ReturnAutoComplete>(),
                    errors = new[]
                    {
                new AppError
                {
                    Type = "Technical",
                    Message = ex.Message
                }
            },
                    meta = null
                };
            }
        }
    }
}


