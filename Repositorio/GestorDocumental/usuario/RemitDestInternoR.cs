using MiApp.Models.Models.GestorDocumental.usuario;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using MiApp.Repository.Repositorio.DataAccess;
namespace MiApp.Services.Service.Usuario
{
    public interface IRemitDestInternoR
    {
        Task<AppResponse<RemitDestInterno>> SolicitaEstructuraUserGestion(
            string user,
            string defaultDbAlias);
        Task<AppResponse<RemitDestInterno>> SolicitaEstructuraIdUsuarioGestion(
            int idUsuarioGestion,
            string defaultDbAlias);
        Task<AppResponse<RemitDestInterno>> SolicitaRelacionUsuarioDocuarchiGestion(
  int IdUsuarioDocuarchi,
  string defaultDbAlias);
    }
    public class RemitDestInternoR : IRemitDestInternoR
    {
        private readonly IEntidadBuilder _EntidadBuilder;
        private readonly IDapperCrudEngine _DaperCrudEngine;
        public RemitDestInternoR(IEntidadBuilder entidadBuilder, IDapperCrudEngine daperCrudEngine)
        {
            _EntidadBuilder = entidadBuilder;
            _DaperCrudEngine = daperCrudEngine;
        }
        /// <summary>
        /// Fecha 2025-10-08
        /// Ing : Miguel Angel Urueta Miranda
        /// </summary>
        /// <param name="user"></param>
        /// <param name="defaultDbAlias"></param>
        /// <returns></returns>
        public async Task<AppResponse<RemitDestInterno>> SolicitaEstructuraUserGestion(
            string user,
            string defaultDbAlias)
        {
            var resultado = new QueryResult<RemitDestInterno>();

            try
            {
                var queryOptionEmp = new QueryOptions
                {
                    TableName = "remit_dest_interno",
                    Filters = new Dictionary<string, object>
            {
                { "Login_Usuario", user }
            },
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField { Column = "Login_Usuario", Direction = "DESC" }
            },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<RemitDestInterno>(queryOptionEmp);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<RemitDestInterno>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1,
                            "RemitDestInternoR.SolicitaEstructuraUserGestion", "")
                    };
                }
                else
                {
                    return new AppResponse<RemitDestInterno>
                    {
                        Success = false,
                        Message = $"Usuario no registrado ({user})",
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1,
                            "RemitDestInternoR.SolicitaEstructuraUserGestion", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<RemitDestInterno>
                {
                    Success = false,
                    Message = "Error consultando usuario gestión. " + ex.Message,
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1,
                        "RemitDestInternoR.SolicitaEstructuraUserGestion", "")
                };
            }
        }

        /// <summary>
        /// Fecha 2025-10-16
        /// Ing. Miguel Angel Urueta Miranda
        /// </summary>
        /// <param name="idUsuarioGestion"></param>
        /// <param name="defaultDbAlias"></param>
        /// <returns></returns>
        public async Task<AppResponse<RemitDestInterno>> SolicitaEstructuraIdUsuarioGestion(
            int idUsuarioGestion,
            string defaultDbAlias)
        {
            var resultado = new QueryResult<RemitDestInterno>();

            try
            {
                var queryOptionEmp = new QueryOptions
                {
                    TableName = "remit_dest_interno",
                    Filters = new Dictionary<string, object>
            {
                { "id_Remit_Dest_Int", idUsuarioGestion }
            },
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField { Column = "id_Remit_Dest_Int", Direction = "DESC" }
            },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<RemitDestInterno>(queryOptionEmp);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<RemitDestInterno>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1,
                            "RemitDestInternoR.SolicitaEstructuraIdUsuarioGestion", "")
                    };
                }
                else
                {
                    return new AppResponse<RemitDestInterno>
                    {
                        Success = false,
                        Message = $"Imposible encontrar la estructura del usuario de gestión ({idUsuarioGestion})",
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1,
                            "RemitDestInternoR.SolicitaEstructuraIdUsuarioGestion", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<RemitDestInterno>
                {
                    Success = false,
                    Message = "Error consultando usuario gestión. " + ex.Message,
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1,
                        "RemitDestInternoR.SolicitaEstructuraIdUsuarioGestion", "")
                };
            }
        }

        public async Task<AppResponse<RemitDestInterno>> SolicitaRelacionUsuarioDocuarchiGestion(
    int IdUsuarioDocuarchi,
    string defaultDbAlias)
        {
            var resultado = new QueryResult<RemitDestInterno>();

            try
            {
                var queryOptionEmp = new QueryOptions
                {
                    TableName = "remit_dest_interno",
                    Filters = new Dictionary<string, object>
            {
                { "RELACION_DA", IdUsuarioDocuarchi }
            },
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField { Column = "Login_Usuario", Direction = "DESC" }
            },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<RemitDestInterno>(queryOptionEmp);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<RemitDestInterno>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(
                            resultadoD,
                            1,
                            1,
                            "RemitDestInternoR.SolicitaRelacionUsuarioDocuarchiGestion",
                            "")
                    };
                }
                else
                {
                    return new AppResponse<RemitDestInterno>
                    {
                        Success = false,
                        Message = $"Imposible encontrar la relación del usuario DocuArchi ({IdUsuarioDocuarchi}) con el usuario de gestión.",
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(
                            resultadoD,
                            1,
                            1,
                            "RemitDestInternoR.SolicitaRelacionUsuarioDocuarchiGestion",
                            "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<RemitDestInterno>
                {
                    Success = false,
                    Message = "Error consultando usuario gestion.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultado,
                        1,
                        1,
                        "RemitDestInternoR.SolicitaRelacionUsuarioDocuarchiGestion",
                        "")
                };
            }
        }
   


     
    }


}
