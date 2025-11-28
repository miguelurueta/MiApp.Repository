using MiApp.Models.Account;
using MiApp.Repository.ErrorController;
using MiApp.Repository.Repositorio.DataAccess;
using MiApp.Repository.DataAccess;

namespace DocuArchiCore.Repositorio.Account
{
    public interface IGestorModuloR
    {
        Task<AppResponse<object>> SolicitaModulosEmpresa(int IdEmpresaGestion);
        Task<AppResponse<object>> SolicitaTipoModulo(int IdEmpresaGestion);
        Task<AppResponse<GestorModulo>> SolicitaEstructuraConexionModulo(int IdEmpresa);
        Task<AppResponse<GestorModulo>> SolicitaEstructuraModulo(int IdModulo);
        Task<AppResponse<GestorModulo>> SolicitaEstructuraModuloDefaultWorkflowGestor(int IdModuloGestor);
        Task<AppResponse<GestorModulo>> SolicitaEstructuraConexionModuloTipo(string TipoModulo);
    }

    public class GestorModuloR : IGestorModuloR
    {
        private readonly IEntidadBuilder _EntidadBuilder;
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public GestorModuloR(IDapperCrudEngine DaperCrudEngine, IEntidadBuilder IEntidadBuilder)
        {
            _DaperCrudEngine = DaperCrudEngine;
            _EntidadBuilder = IEntidadBuilder;
        }

        public async Task<AppResponse<object>> SolicitaModulosEmpresa(int IdEmpresaGestion)
        {
            var resultado = new QueryResult<object>();

            try
            {
                var queryOptionEmp = new QueryOptions
                {
                    TableName = "gestor_modulos",
                    Columns = new List<string> { "ID_MODULO", "NOMBRE_MODULO" },
                    Filters = new Dictionary<string, object>
                {
                    { "EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA", IdEmpresaGestion },
                    { "ESTADO_MODULO", 1 }
                },
                    OrderByFields = new List<OrderByField>
                {
                    new OrderByField { Column = "DEFAULT_MODULO", Direction = "DESC" },
                    new OrderByField { Column = "NOMBRE_MODULO", Direction = "ASC" }
                },
                    Limit = 100
                };

                resultado = await _DaperCrudEngine.GetAllAsync<object>(queryOptionEmp);

                if (resultado.Success && resultado.Data != null  && resultado.Data.Any())
                {
                    return new AppResponse<object>
                    {
                        Success = true,
                        Message = "Módulos obtenidos correctamente.",
                        Data = resultado.Data,
                        Meta = AppMetaBuilder.Build(resultado, 1, 1, "GestorModuloR.SolicitaModulosEmpresa", "")
                    };
                }
                else
                {
                    return new AppResponse<object>
                    {
                        Success = false,
                        Message = "No se encontraron módulos activos para la empresa especificada.",
                        ErrorMessage = resultado.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultado, 1, 1, "GestorModuloR.SolicitaModulosEmpresa", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<object>
                {
                    Success = false,
                    Message = "Error al consultar los módulos de la empresa. " + ex.Message,
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "GestorModuloR.SolicitaModulosEmpresa", "")
                };
            }
        }

        public async Task<AppResponse<object>> SolicitaTipoModulo(int IdModulo)
        {
            var resultado = new QueryResult<object>();

            try
            {
                var queryOptionEmp = new QueryOptions
                {
                    TableName = "gestor_modulos",
                    Columns = new List<string> { "TIPO_MODULO" },
                    Filters = new Dictionary<string, object>
                {
                    { "ID_MODULO", IdModulo }
                },
                    OrderByFields = new List<OrderByField>
                {
                    new OrderByField { Column = "ID_MODULO", Direction = "DESC" }
                },
                    Limit = 1
                };

                resultado = await _DaperCrudEngine.GetAllAsync<object>(queryOptionEmp);

                if (resultado.Success && resultado.Data != null && resultado.Data.Any())
                {
                    return new AppResponse<object>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultado.Data,
                        Meta = AppMetaBuilder.Build(resultado, 1, 1, "GestorModuloR.SolicitaTipoModulo", "")
                    };
                }
                else
                {
                    return new AppResponse<object>
                    {
                        Success = false,
                        Message = "No se encontraron módulos activos para la empresa especificada.",
                        ErrorMessage = resultado.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultado, 1, 1, "GestorModuloR.SolicitaTipoModulo", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<object>
                {
                    Success = false,
                    Message = "Error consultando tipo modulo.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "GestorModuloR.SolicitaTipoModulo", "")
                };
            }
        }

        public async Task<AppResponse<GestorModulo>> SolicitaEstructuraConexionModulo(int IdEmpresa)
        {
            var resultado = new QueryResult<GestorModulo>();

            try
            {
                var queryOptionEmp = new QueryOptions
                {
                    TableName = "gestor_modulos",
                    Filters = new Dictionary<string, object>
                {
                    { "EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA", IdEmpresa },
                    { "ESTADO_MODULO", 1 }
                },
                    OrderByFields = new List<OrderByField>
                {
                    new OrderByField { Column = "ID_MODULO", Direction = "DESC" }
                }
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<object>(queryOptionEmp);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<GestorModulo>
                    {
                        Success = true,
                        Message = "YES",
                        Data = (GestorModulo)resultadoD.Data,
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GestorModuloR.SolicitaTipoModulo", "")
                    };
                }
                else
                {
                    return new AppResponse<GestorModulo>
                    {
                        Success = false,
                        Message = "No se encontraron módulos activos para la empresa especificada.",
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GestorModuloR.SolicitaTipoModulo", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<GestorModulo>
                {
                    Success = false,
                    Message = "Error consultado tipo modulo.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "GestorModuloR.SolicitaTipoModulo", "")
                };
            }
        }

        public async Task<AppResponse<GestorModulo>> SolicitaEstructuraModulo(int IdModulo)
        {
            var resultado = new QueryResult<GestorModulo>();

            try
            {
                var queryOptionEmp = new QueryOptions
                {
                    TableName = "gestor_modulos",
                    Filters = new Dictionary<string, object>
                {
                    { "ID_MODULO", IdModulo }
                },
                    OrderByFields = new List<OrderByField>
                {
                    new OrderByField { Column = "ID_MODULO", Direction = "DESC" }
                }
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<GestorModulo>(queryOptionEmp);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())            {
                    return new AppResponse<GestorModulo>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GestorModuloR.SolicitaEstructuraModulo", "")
                    };
                }
                else
                {
                    return new AppResponse<GestorModulo>
                    {
                        Success = false,
                        Message = "No se encontraron módulos activos para la empresa especificada.",
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GestorModuloR.SolicitaEstructuraModulo", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<GestorModulo>
                {
                    Success = false,
                    Message = "Error consultando tipo módulo.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "GestorModuloR.SolicitaEstructuraModulo", "")
                };
            }
        }

        public async Task<AppResponse<GestorModulo>> SolicitaEstructuraModuloDefaultWorkflowGestor(int IdModuloGestor)
        {
            var resultado = new QueryResult<GestorModulo>();

            try
            {
                var queryOptionEmp = new QueryOptions
                {
                    TableName = "gestor_modulos",
                    Filters = new Dictionary<string, object>
                {
                    { "WF_DEFAULT_GESTOR", IdModuloGestor }
                },
                    OrderByFields = new List<OrderByField>
                {
                    new OrderByField { Column = "WF_DEFAULT_GESTOR", Direction = "DESC" }
                }
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<GestorModulo>(queryOptionEmp);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<GestorModulo>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GestorModuloR.SolicitaEstructuraModuloDefaultWorkflowGestor", "")
                    };
                }
                else
                {
                    return new AppResponse<GestorModulo>
                    {
                        Success = false,
                        Message = "No se encontró módulo workflow default relacionado al módulo gestor. " + resultadoD.Message,
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GestorModuloR.SolicitaEstructuraModuloDefaultWorkflowGestor", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<GestorModulo>
                {
                    Success = false,
                    Message = "Error consultando módulo default workflow gestor. " + ex.Message,
                    ErrorMessage = "Error consultando módulo default workflow gestor. " + ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "GestorModuloR.SolicitaEstructuraModuloDefaultWorkflowGestor", "")
                };
            }
        }

        public async Task<AppResponse<GestorModulo>> SolicitaEstructuraConexionModuloTipo(string TipoModulo)
        {
            var resultado = new QueryResult<GestorModulo>();

            try
            {
                var queryOptionEmp = new QueryOptions
                {
                    TableName = "gestor_modulos",
                    Filters = new Dictionary<string, object>
                {
                    { "TIPO_MODULO", TipoModulo },
                    { "ESTADO_MODULO", 1 }
                },
                    OrderByFields = new List<OrderByField>
                {
                    new OrderByField { Column = "ID_MODULO", Direction = "DESC" }
                }
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<GestorModulo>(queryOptionEmp);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<GestorModulo>
                    {
                        Success = true,
                        Message = "YES",
                        ErrorMessage = "YES",
                        Data = resultadoD.Data.FirstOrDefault()
                    };
                }
                else
                {
                    return new AppResponse<GestorModulo>
                    {
                        Success = false,
                        Message = "No se encontraron módulos activos para el tipo (" + TipoModulo + ")",
                        ErrorMessage = resultadoD.Message,
                        Data = null
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<GestorModulo>
                {
                    Success = false,
                    Message = "Error consultando tipo módulo conexión " + ex.Message,
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }
    }

}
