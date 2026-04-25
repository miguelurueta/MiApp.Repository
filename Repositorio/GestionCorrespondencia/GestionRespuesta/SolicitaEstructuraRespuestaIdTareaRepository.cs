using System;
using System.Diagnostics;
using System.Data;
using System.Linq;
using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestionCorrespondencia;
using MiApp.Repository.Repositorio.DataAccess;
using Microsoft.Extensions.Logging;
namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta
{
    /// <summary>
    /// Repository para consultar ra_respuesta_radicado filtrando por ID_TAREA_WF.
    /// </summary>
    public interface ISolicitaEstructuraRespuestaIdTareaRepository
    {
        Task<AppResponses<List<RaRespuestaRadicado>>> SolicitaEstructuraRespuestaIdTareaAsync(long idTareaWf, string defaultDbAlias);
    }

    public sealed class SolicitaEstructuraRespuestaIdTareaRepository : ISolicitaEstructuraRespuestaIdTareaRepository
    {
                private readonly ILogger<SolicitaEstructuraRespuestaIdTareaRepository> _logger;
private readonly IDbConnectionFactory _dbConnectionFactory;

        public SolicitaEstructuraRespuestaIdTareaRepository(
    IDbConnectionFactory dbConnectionFactory,
    ILogger<SolicitaEstructuraRespuestaIdTareaRepository> logger)
{
    _dbConnectionFactory = dbConnectionFactory;
    _logger = logger;
}

        public async Task<AppResponses<List<RaRespuestaRadicado>>> SolicitaEstructuraRespuestaIdTareaAsync(long idTareaWf, string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (idTareaWf <= 0)
                {
                    return Validation("idTareaWf", "IdTareaWf requerido");
                }

                const string sql = @"
SELECT
    rr.ID_RESPUESTA_RADICADO AS IdRespuestaRadicado,
    rr.ID_REMIT_DEST_INT AS IdRemitDestInt,
    rr.ID_AREA AS IdArea,
    rr.RADICADO AS Radicado,
    rr.ID_RUTA_WF AS IdRutaWf,
    rr.ID_TAREA_WF AS IdTareaWf,
    rr.FECHA_REGISTRO AS FechaRegistro,
    rr.FECHA_VENCE AS FechaVence,
    rr.DESTINATARIO AS Destinatario,
    rr.DIRECCION_DESTINATARIO AS DireccionDestinatario,
    rr.TRAMITE_DOCUMENTO AS TramiteDocumento,
rr.ASUNTO AS Asunto,
    rr.AREA_RESPONSABLE AS AreaResponsable,
    rr.CARGO_RESPONSABLE AS CargoResponsable,
    rr.USUARIO_RESPONSABLE AS UsuarioResponsable,
    rr.TIPO_RESPUESTA AS TipoRespuesta,
    rr.TipoRadicado AS TipoRadicado,
    rr.IdTipoRadicado AS IdTipoRadicado
FROM ra_respuesta_radicado rr
WHERE rr.ID_TAREA_WF = @idTareaWf
";

                using var conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                var sw = Stopwatch.StartNew();
                var dbName = await conn.ExecuteScalarAsync<string>("SELECT DATABASE()");
                var rows = (await conn.QueryAsync<RaRespuestaRadicado>(sql, new { idTareaWf })).AsList();
                sw.Stop();

                _logger.LogInformation(
                    "SolicitaEstructuraRespuestaIdTarea: idTareaWf={IdTareaWf} alias={Alias} db={Db} rows={Rows} ms={Ms}",
                    idTareaWf,
                    defaultDbAlias.Trim(),
                    dbName,
                    rows.Count,
                    sw.ElapsedMilliseconds
                );

                if (rows.Count == 0)
                {
                    return new AppResponses<List<RaRespuestaRadicado>>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = [],
                        meta = new AppMeta { Status = "empty" },
                        errors = []
                    };
                }

                // Guardrail técnico: si la consulta retorna filas pero el mapeo dejó IdTareaWf vacío,
                // evitar fallas silenciosas en flujos posteriores.
                if (rows.Any(r => !r.IdTareaWf.HasValue || r.IdTareaWf.Value == 0))
                {
                    return new AppResponses<List<RaRespuestaRadicado>>
                    {
                        success = false,
                        message = "Inconsistencia de mapeo (alias/DTO) al consultar ra_respuesta_radicado",
                        data = [],
                        errors =
                        [
                            new AppError
                            {
                                Type = "Mapping",
                                Field = "IdTareaWf",
                                Message = "La consulta retornó filas pero IdTareaWf llegó vacío. Verifique alias SQL y DTO/modelo."
                            }
                        ]
                    };
                }

                return new AppResponses<List<RaRespuestaRadicado>>
                {
                    success = true,
                    message = "YES",
                    data = rows,
                    meta = new AppMeta { Status = "success" },
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<RaRespuestaRadicado>>
                {
                    success = false,
                    message = "Inconsistencia general al consultar ra_respuesta_radicado " + ex.Message,
                    data = [],
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "defaultDbAlias",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static AppResponses<List<RaRespuestaRadicado>> Validation(string field, string message)
        {
            return new AppResponses<List<RaRespuestaRadicado>>
            {
                success = false,
                message = message,
                data = [],
                errors =
                [
                    new AppError
                    {
                        Type = "Validation",
                        Field = field,
                        Message = message
                    }
                ]
            };
        }
    }
}



