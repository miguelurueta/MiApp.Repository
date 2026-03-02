using Dapper;
using MiApp.Models.Models.Auntetnicacion.Recovery;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using System;
using System.Collections.Generic;
using System.Data;
using System.Text;

namespace MiApp.Repository.Repositorio.Autenticacion.Recovery
{
    public interface IRecoverTokenConsumedRepository
    {
        Task<AppResponse<RecoverTokenConsumed>> SolicitaExistenteTokenConsumido(
      string jti,
      string defaultDbAlias);
        Task<AppResponse<object>> RegistraTokenCONSUMIDO(
        string jti,
        string defaultAlias);
    }
    public class RecoverTokenConsumedRepository : IRecoverTokenConsumedRepository
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public RecoverTokenConsumedRepository(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        // ─────────────────────────────────────────────
        // Verifica si el token (jti) ya fue consumido
        // ─────────────────────────────────────────────
        public async Task<AppResponse<RecoverTokenConsumed>> SolicitaExistenteTokenConsumido(
      string jti,
      string defaultDbAlias)
        {
            var resultado = new QueryResult<RecoverTokenConsumed>();

            try
            {
                var options = new QueryOptions
                {
                    TableName = "ra_recover_token_consumed",
                    Filters = new Dictionary<string, object>
            {
                { "jti", jti }
            },
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField { Column = "consumed_at_utc", Direction = "DESC" }
            },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine
                    .GetAllAsync<RecoverTokenConsumed>(options);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<RecoverTokenConsumed>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.First(),
                        Meta = AppMetaBuilder.Build(
                            resultadoD,
                            1,
                            1,
                            "RecoverTokenConsumedR.SolicitaExistenteTokenConsumido",
                            ""
                        )
                    };
                }

                return new AppResponse<RecoverTokenConsumed>
                {
                    Success = false,
                    Message = "El token no ha sido consumido.",
                    ErrorMessage = resultadoD.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultadoD,
                        1,
                        1,
                        "RecoverTokenConsumedR.SolicitaExistenteTokenConsumido",
                        ""
                    )
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<RecoverTokenConsumed>
                {
                    Success = false,
                    Message = "Error consultando token consumido. " + ex.Message,
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultado,
                        1,
                        1,
                        "RecoverTokenConsumedR.SolicitaExistenteTokenConsumido",
                        ""
                    )
                };
            }
        }


        // ─────────────────────────────────────────────
        // Registra el token como consumido
        // ─────────────────────────────────────────────
        public async Task<AppResponse<object>> RegistraTokenCONSUMIDO(
     string jti,
     string defaultAlias)
        {
            try
            {
                // ----------------------------------------------------------
                // 1️⃣ Construir entidad
                // ----------------------------------------------------------
                var tokenConsumido = new RecoverTokenConsumed
                {
                    jti = jti,
                    consumed_at_utc = DateTime.UtcNow
                };

                // ----------------------------------------------------------
                // 2️⃣ Opciones DAPER para INSERT
                // ----------------------------------------------------------
                var options = new QueryOptions
                {
                    TableName = "ra_recover_token_consumed",
                    DefaultAlias = defaultAlias,
                    EnableAudit = true
                };

                // ----------------------------------------------------------
                // 3️⃣ INSERTAR EN BD
                // ----------------------------------------------------------
                var result = await _DaperCrudEngine.InsertAsync(
                    options,
                    tokenConsumido,
                    "",
                    false
                );

                // ----------------------------------------------------------
                // 4️⃣ Retorno estándar
                // ----------------------------------------------------------
                return new AppResponse<object>
                {
                    Success = result.Success,
                    Message = result.Message,
                    ErrorMessage = result.ErrorMessage,
                    Data = result.Data
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<object>
                {
                    Success = false,
                    Message = "Error registrando token consumido.",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }


    }
}

