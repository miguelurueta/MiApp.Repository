using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MiApp.Models.Models.Docuarchi.Usuario;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using MiApp.Services.Service;

namespace MiApp.Repository.Repositorio.Docuarchi.Usuario
{
    public interface IUsuariosDAR
    {
        Task<AppResponse<UsuariosDA>> SolicitaEstructuraUserDocuarchi(string user, string defaultDbAlias);
      
        Task<AppResponse<UsuariosDA>> SolicitaEstructuraIdUsuarioDocuarchi(int idUsuarioDocuarchi, string defaultDbAlias);
    }

    public class UsuariosDAR : IUsuariosDAR
    {
        private readonly IDapperCrudEngine _daperCrudEngine;
       
        public UsuariosDAR(IDapperCrudEngine daperCrudEngine)
        {
            _daperCrudEngine = daperCrudEngine;
        }

        // --------------------------------------------------------
        // 🔹 Solicita estructura por usuario (idusuario)
        // --------------------------------------------------------
        public async Task<AppResponse<UsuariosDA>> SolicitaEstructuraUserDocuarchi(string user, string defaultDbAlias)
        {
            var resultado = new QueryResult<UsuariosDA>();

            try
            {
                var options = new QueryOptions
                {
                    TableName = "usuarios_da",
                    Filters = new Dictionary<string, object>
                    {
                        { "idusuario", user }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "idusuario", Direction = "DESC" }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _daperCrudEngine.GetAllAsync<UsuariosDA>(options);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<UsuariosDA>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.First(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "UsuariosDAR.SolicitaEstructuraUserDocuarchi", "")
                    };
                }

                return new AppResponse<UsuariosDA>
                {
                    Success = false,
                    Message = "Ups, no encontramos tu usuario.",
                    ErrorMessage = resultadoD.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "UsuariosDAR.SolicitaEstructuraUserDocuarchi", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<UsuariosDA>
                {
                    Success = false,
                    Message = "Error consultando usuario docuarchi. " + ex.Message,
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "UsuariosDAR.SolicitaEstructuraUserDocuarchi", "")
                };
            }
        }

        // --------------------------------------------------------
        // 🔹 Solicita estructura por ID (Clave_Usuario)
        // --------------------------------------------------------
        public async Task<AppResponse<UsuariosDA>> SolicitaEstructuraIdUsuarioDocuarchi(int idUsuarioDocuarchi, string defaultDbAlias)
        {
            var resultado = new QueryResult<UsuariosDA>();

            try
            {
                var options = new QueryOptions
                {
                    TableName = "usuarios_da",
                    Filters = new Dictionary<string, object>
                    {
                        { "Clave_Usuario", idUsuarioDocuarchi }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "Clave_Usuario", Direction = "DESC" }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _daperCrudEngine.GetAllAsync<UsuariosDA>(options);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<UsuariosDA>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.First(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "UsuariosDAR.SolicitaEstructuraIdUsuarioDocuarchi", "")
                    };
                }

                return new AppResponse<UsuariosDA>
                {
                    Success = false,
                    Message = "Ups, no encontramos tu usuario.",
                    ErrorMessage = resultadoD.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "UsuariosDAR.SolicitaEstructuraIdUsuarioDocuarchi", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<UsuariosDA>
                {
                    Success = false,
                    Message = "Error consultando usuario docuarchi. " + ex.Message,
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "UsuariosDAR.SolicitaEstructuraIdUsuarioDocuarchi", "")
                };
            }
        }

        
    }
}

