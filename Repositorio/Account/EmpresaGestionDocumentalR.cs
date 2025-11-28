using MiApp.Models.Account;
using  MiApp.Repository.Repositorio.Account;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using MiApp.Repository.Repositorio.DataAccess;


namespace MiApp.Repository.Repositorio.Account
{
    public interface IEmpresaGestionDocumentalR
    {
        Task<AppResponse<EmpresaGestionDocumental>> SolicitaEstructuraEmpresa();
        Task<AppResponse<EmpresaGestionDocumental>> SolicitaEstructuraEmpresaPorId(int IdEmpresa);
    }

    public class EmpresaGestionDocumentalR : IEmpresaGestionDocumentalR
    {
        private readonly DataAccess.IEntidadBuilder _EntidadBuilder;
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public EmpresaGestionDocumentalR(IDapperCrudEngine DaperCrudEngine, IEntidadBuilder EntidadBuilder)
        {
            _DaperCrudEngine = DaperCrudEngine;
            _EntidadBuilder = EntidadBuilder;
        }

        /// <summary>
        /// Solicita la estructura de la empresa 
        /// </summary>
        /// <returns>Identificación de la empresa y razón social</returns>
        public async Task<AppResponse<EmpresaGestionDocumental>> SolicitaEstructuraEmpresa()
        {
            var resultado = new QueryResult<EmpresaGestionDocumental>();
            try
            {
                var queryOptionEmp = new QueryOptions
                {
                    TableName = "empresa_gestion_documental",
                    Columns = new List<string> { "ID_EMPRESA", "RAZON_SOCIAL_EMPRESA" },
                    Filters = new Dictionary<string, object> { { "ESTADO_EMPRESA", 1 } },
                    OrderByFields = new List<OrderByField>
                {
                    new OrderByField { Column = "ID_EMPRESA", Direction = "DESC" }
                },
                    Limit = 1
                };

                // Cambiar el tipo a EmpresaGestionDocumental
                resultado = await _DaperCrudEngine.GetAllAsync<EmpresaGestionDocumental>(queryOptionEmp);

                if (resultado.Success && resultado.Data != null)
                {
                    return new AppResponse<EmpresaGestionDocumental>
                    {
                        Success = true,
                        Message = "YES",
                        ErrorMessage = "YES",
                        Data = resultado.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultado, 1, 1, "EmpresaGestionDocumentalR.SolicitaEstructuraEmpresa", "")
                    };
                }
                else
                {
                    return new AppResponse<EmpresaGestionDocumental>
                    {
                        Success = false,
                        Message = "No se encontró información de la empresa.",
                        ErrorMessage = resultado.Message,
                        Meta = AppMetaBuilder.Build(resultado, 1, 1, "EmpresaGestionDocumentalR.SolicitaEstructuraEmpresa", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<EmpresaGestionDocumental>
                {
                    Success = false,
                    Message = "Error al consultar la estructura de la empresa.",
                    ErrorMessage = ex.Message,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "EmpresaGestionDocumentalR.SolicitaEstructuraEmpresa")
                };
            }
        }

        public async Task<AppResponse<EmpresaGestionDocumental>> SolicitaEstructuraEmpresaPorId(int IdEmpresa)
        {
            var resultado = new QueryResult<EmpresaGestionDocumental>();
            try
            {
                var queryOptionEmp = new QueryOptions
                {
                    TableName = "empresa_gestion_documental",
                    Filters = new Dictionary<string, object> { { "ID_EMPRESA", IdEmpresa } },
                    OrderByFields = new List<OrderByField>
                {
                    new OrderByField { Column = "ID_EMPRESA", Direction = "DESC" }
                },
                    Limit = 1
                };

                // Cambiar el tipo a EmpresaGestionDocumental
                resultado = await _DaperCrudEngine.GetAllAsync<EmpresaGestionDocumental>(queryOptionEmp);

                if (resultado.Success && resultado.Data != null)
                {
                    return new AppResponse<EmpresaGestionDocumental>
                    {
                        Success = true,
                        Message = "YES",
                        ErrorMessage = "YES",
                        Data = resultado.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultado, 1, 1, "EmpresaGestionDocumentalR.SolicitaEstructuraEmpresaPorId", "")
                    };
                }
                else
                {
                    return new AppResponse<EmpresaGestionDocumental>
                    {
                        Success = false,
                        Message = "No se encontró información de la empresa.",
                        ErrorMessage = resultado.Message,
                        Meta = AppMetaBuilder.Build(resultado, 1, 1, "EmpresaGestionDocumentalR.SolicitaEstructuraEmpresaPorId", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<EmpresaGestionDocumental>
                {
                    Success = false,
                    Message = "Error al consultar la estructura de la empresa.",
                    ErrorMessage = ex.Message,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "EmpresaGestionDocumentalR.SolicitaEstructuraEmpresaPorId")
                };
            }
        }
    }

}
