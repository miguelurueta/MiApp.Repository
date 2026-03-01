using MiApp.Models.Models.Auntetnicacion;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using System;
using System.Collections.Generic;
using System.Text;

namespace MiApp.Repository.Repositorio.Autenticacion
{
    public interface ISecondFactorChallengeRepository
    {
        Task<AppResponse<object>> InsertAsync(
        AuthSecondFactorChallengeDA entity,
        string defaultAlias);

        Task<AppResponse<AuthSecondFactorChallengeDA>> GetByChallengeIdAsync(
            Guid challengeId,
            string defaultAlias);

        Task<AppResponse<object>> IncrementAttemptsAsync(
            Guid challengeId,
            string defaultAlias);

        Task<AppResponse<object>> ConsumeAsync(
            Guid challengeId,
            string defaultAlias);
    }
    public class SecondFactorChallengeRepository : ISecondFactorChallengeRepository
    {
        private readonly IDapperCrudEngine _daperCrudEngine;

        public SecondFactorChallengeRepository(IDapperCrudEngine daperCrudEngine)
        {
            _daperCrudEngine = daperCrudEngine;
        }

        // ----------------------------------------------------------
        // 1️⃣ INSERTAR CHALLENGE (EMAIL / FUTURO TOTP)
        // ----------------------------------------------------------
        public async Task<AppResponse<object>> InsertAsync(
            AuthSecondFactorChallengeDA entity,
            string defaultAlias)
        {
            try
            {
                var options = new QueryOptions
                {
                    TableName = "ra_auth_second_factor_challenge",
                    DefaultAlias = defaultAlias,
                    EnableAudit = true
                };

                var result = await _daperCrudEngine
                    .InsertAsync(options, entity, "SecondFactorService", false);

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
                    Message = "Error insertando challenge de segundo factor",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }

        // ----------------------------------------------------------
        // 2️⃣ CONSULTAR CHALLENGE POR ID
        // ----------------------------------------------------------
        public async Task<AppResponse<AuthSecondFactorChallengeDA>> GetByChallengeIdAsync(
            Guid challengeId,
            string defaultAlias)
        {
            var resultado = new QueryResult<AuthSecondFactorChallengeDA>();

            try
            {
                var options = new QueryOptions
                {
                    TableName = "ra_auth_second_factor_challenge",
                    Filters = new Dictionary<string, object>
                {
                    { "ChallengeId", challengeId }
                },
                    Limit = 1,
                    DefaultAlias = defaultAlias
                };

                var resultadoD = await _daperCrudEngine
                    .GetAllAsync<AuthSecondFactorChallengeDA>(options);

                if (resultadoD.Success && resultadoD.Data.Any())
                {
                    return new AppResponse<AuthSecondFactorChallengeDA>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.First(),
                        Meta = AppMetaBuilder.Build(
                            resultadoD,
                            1,
                            1,
                            "SecondFactorChallengeRepository.GetByChallengeIdAsync",
                            ""
                        )
                    };
                }

                return new AppResponse<AuthSecondFactorChallengeDA>
                {
                    Success = false,
                    Message = "Challenge no encontrado",
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultadoD,
                        0,
                        0,
                        "SecondFactorChallengeRepository.GetByChallengeIdAsync",
                        ""
                    )
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<AuthSecondFactorChallengeDA>
                {
                    Success = false,
                    Message = "Error consultando challenge",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultado,
                        0,
                        0,
                        "SecondFactorChallengeRepository.GetByChallengeIdAsync",
                        ""
                    )
                };
            }
        }

        // ----------------------------------------------------------
        // 3️⃣ INCREMENTAR INTENTOS
        // ----------------------------------------------------------
        public async Task<AppResponse<object>> IncrementAttemptsAsync(
     Guid challengeId,
     string defaultAlias)
        {
            try
            {
                // 1️⃣ Obtener challenge actual
                var getResp = await GetByChallengeIdAsync(challengeId, defaultAlias);
                if (!getResp.Success || getResp.Data == null)
                {
                    return new AppResponse<object>
                    {
                        Success = false,
                        Message = "No se pudo obtener el challenge para incrementar intentos",
                        Data = null
                    };
                }

                var challenge = getResp.Data;
                challenge.Attempts += 1;

                // 2️⃣ Preparar UPDATE
                var options = new QueryOptions
                {
                    TableName = "ra_auth_second_factor_challenge",
                    Filters = new Dictionary<string, object>
            {
                { "ChallengeId", challengeId }
            },
                    DefaultAlias = defaultAlias,
                    EnableAudit = true
                };

                // 3️⃣ Actualizar entidad completa (patrón estándar)
                var result = await _daperCrudEngine
                    .UpdateAsync(options, challenge, "SecondFactorService");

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
                    Message = "Error incrementando intentos del challenge",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }


        // ----------------------------------------------------------
        // 4️⃣ CONSUMIR CHALLENGE
        // ----------------------------------------------------------
        public async Task<AppResponse<object>> ConsumeAsync(
                                            Guid challengeId,
                                            string defaultAlias)
        {
            try
            {
                // 1️⃣ Obtener challenge
                var getResp = await GetByChallengeIdAsync(challengeId, defaultAlias);
                if (!getResp.Success || getResp.Data == null)
                {
                    return new AppResponse<object>
                    {
                        Success = false,
                        Message = "No se pudo obtener el challenge para consumirlo",
                        Data = null
                    };
                }

                var challenge = getResp.Data;
                challenge.Consumed = true;

                // 2️⃣ Preparar UPDATE
                var options = new QueryOptions
                {
                    TableName = "ra_auth_second_factor_challenge",
                    Filters = new Dictionary<string, object>
            {
                { "ChallengeId", challengeId }
            },
                    DefaultAlias = defaultAlias,
                    EnableAudit = true
                };

                // 3️⃣ Update estándar
                var result = await _daperCrudEngine
                    .UpdateAsync(options, challenge, "SecondFactorService");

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
                    Message = "Error consumiendo challenge",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }

    }
}
