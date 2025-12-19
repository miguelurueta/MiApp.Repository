
using MiApp.Models.Models.Docuarchi.Grupo; // Ajusta al namespace real de tu modelo

using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Docuarchi.Grupo
{
    public interface IRelacionUsuGrupR
    {
        Task<AppResponse<RelacionUsuGrup>> SolicitaRelacionUsuarioGrupo(
            int idUsuarioDocuarchi,
            string defaultDbAlias);
    }

    public class RelacionUsuGrupR : IRelacionUsuGrupR
    {
        private readonly IEntidadBuilder _entidadBuilder;
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public RelacionUsuGrupR(
            IEntidadBuilder entidadBuilder,
            IDapperCrudEngine dapperCrudEngine)
        {
            _entidadBuilder = entidadBuilder;
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <summary>
        /// Solicita la relación del usuario DocuArchi con su grupo asignado.
        /// 2025-10-06 - Miguel Angel Urueta Miranda
        /// </summary>
        public async Task<AppResponse<RelacionUsuGrup>> SolicitaRelacionUsuarioGrupo(
            int idUsuarioDocuarchi,
            string defaultDbAlias)
        {
            var resultado = new QueryResult<RelacionUsuGrup>();

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "relacion_usu_grup",
                    Filters = new Dictionary<string, object>
                    {
                        { "USUARIOS_DA_Clave_Usuario", idUsuarioDocuarchi }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField
                        {
                            Column = "USUARIOS_DA_Clave_Usuario",
                            Direction = "DESC"
                        }
                    },
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _dapperCrudEngine.GetAllAsync<RelacionUsuGrup>(queryOptions);

                // ----------------------------
                // VALIDACIONES
                // ----------------------------
                if (resultadoD == null)
                {
                    return new AppResponse<RelacionUsuGrup>
                    {
                        Success = false,
                        Message = "No se recibió respuesta del motor Dapper.",
                        ErrorMessage = "NULL_RESPONSE",
                        Data = null
                    };
                }

                if (resultadoD.Success &&
                    resultadoD.Data != null &&
                    resultadoD.Data.Any())
                {
                    return new AppResponse<RelacionUsuGrup>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1,
                                "RelacionUsuGrupR.SolicitaRelacionUsuarioGrupo", "")
                    };
                }

                // ⚠ NO_RECORD_FOUND — Esto NO es error
                return new AppResponse<RelacionUsuGrup>
                {
                    Success = true,
                    Message = "NO_RECORD_FOUND",
                    ErrorMessage = null,
                    Data = null
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<RelacionUsuGrup>
                {
                    Success = false,
                    Message = "Error consultando relación usuario DocuArchi → Grupo.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 0, 0,
                            "RelacionUsuGrupR.SolicitaRelacionUsuarioGrupo", "")
                };
            }
        }
    }
}

