using System;
using System.Diagnostics;
using System.Linq;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestionCorrespondencia.Core;
using MiApp.Repository.DataAccess;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.Core
{
    public sealed class UpdateIdTareaWfResult
    {
        public bool Success { get; init; }
        public int RowsAffected { get; init; }
        public string? ErrorMessage { get; init; }
    }

    internal sealed class RespuestaRadicadoIdRow
    {
        public int IdRespuestaRadicado { get; set; }
    }

    /// <summary>
    /// Repository para consultar y sincronizar ra_respuesta_radicado por ID_TAREA_WF.
    /// </summary>
    public interface ISolicitaEstructuraRespuestaIdTareaRepository
    {
        Task<AppResponses<List<RaRespuestaRadicado>>> SolicitaEstructuraRespuestaIdTareaAsync(long idTareaWf, string defaultDbAlias);
        Task<UpdateIdTareaWfResult> ActualizaIdTareaWfPorRadicadoAsync(long idTareaWf, string radicado, string defaultDbAlias);
    }

    public sealed class SolicitaEstructuraRespuestaIdTareaRepository : ISolicitaEstructuraRespuestaIdTareaRepository
    {
        private readonly ILogger<SolicitaEstructuraRespuestaIdTareaRepository> _logger;
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public SolicitaEstructuraRespuestaIdTareaRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<SolicitaEstructuraRespuestaIdTareaRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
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

                var options = new QueryOptions
                {
                    TableName = "ra_respuesta_radicado",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "ID_RESPUESTA_RADICADO AS IdRespuestaRadicado",
                        "ID_REMIT_DEST_INT AS IdRemitDestInt",
                        "ID_AREA AS IdArea",
                        "RADICADO AS Radicado",
                        "ID_RUTA_WF AS IdRutaWf",
                        "ID_TAREA_WF AS IdTareaWf",
                        "FECHA_REGISTRO AS FechaRegistro",
                        "FECHA_VENCE AS FechaVence",
                        "DESTINATARIO AS Destinatario",
                        "DIRECCION_DESTINATARIO AS DireccionDestinatario",
                        "TRAMITE_DOCUMENTO AS TramiteDocumento",
                        "ASUNTO AS Asunto",
                        "AREA_RESPONSABLE AS AreaResponsable",
                        "CARGO_RESPONSABLE AS CargoResponsable",
                        "USUARIO_RESPONSABLE AS UsuarioResponsable",
                        "TIPO_RESPUESTA AS TipoRespuesta",
                        "TipoRadicado AS TipoRadicado",
                        "IdTipoRadicado AS IdTipoRadicado"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_TAREA_WF"] = idTareaWf
                    }
                };

                var sw = Stopwatch.StartNew();
                var queryResult = await _dapperCrudEngine.GetAllAsync<RaRespuestaRadicado>(options);
                sw.Stop();

                if (!queryResult.Success)
                {
                    return new AppResponses<List<RaRespuestaRadicado>>
                    {
                        success = false,
                        message = string.IsNullOrWhiteSpace(queryResult.Message) ? "Error al consultar ra_respuesta_radicado" : queryResult.Message,
                        data = [],
                        errors =
                        [
                            new AppError
                            {
                                Type = "Repository",
                                Field = "ID_TAREA_WF",
                                Message = string.IsNullOrWhiteSpace(queryResult.ErrorMessage) ? "Error de consulta" : queryResult.ErrorMessage
                            }
                        ]
                    };
                }

                var rows = queryResult.Data?.ToList() ?? [];
                _logger.LogInformation(
                    "SolicitaEstructuraRespuestaIdTarea: idTareaWf={IdTareaWf} alias={Alias} rows={Rows} ms={Ms}",
                    idTareaWf,
                    defaultDbAlias.Trim(),
                    rows.Count,
                    sw.ElapsedMilliseconds);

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

        public async Task<UpdateIdTareaWfResult> ActualizaIdTareaWfPorRadicadoAsync(long idTareaWf, string radicado, string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return new UpdateIdTareaWfResult { Success = false, RowsAffected = 0, ErrorMessage = "DefaultDbAlias requerido" };
                }

                if (idTareaWf <= 0)
                {
                    return new UpdateIdTareaWfResult { Success = false, RowsAffected = 0, ErrorMessage = "IdTareaWf requerido" };
                }

                if (string.IsNullOrWhiteSpace(radicado))
                {
                    return new UpdateIdTareaWfResult { Success = false, RowsAffected = 0, ErrorMessage = "Radicado requerido" };
                }

                var radicadoTrimmed = radicado.Trim();
                var selectCandidates = new QueryOptions
                {
                    TableName = "ra_respuesta_radicado",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "ID_RESPUESTA_RADICADO AS IdRespuestaRadicado"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["RADICADO"] = radicadoTrimmed
                    },
                    RawConditions =
                    [
                        "AND (ID_TAREA_WF IS NULL OR ID_TAREA_WF = 0)"
                    ]
                };

                var candidates = await _dapperCrudEngine.GetAllAsync<RespuestaRadicadoIdRow>(selectCandidates);
                if (!candidates.Success)
                {
                    return new UpdateIdTareaWfResult
                    {
                        Success = false,
                        RowsAffected = 0,
                        ErrorMessage = string.IsNullOrWhiteSpace(candidates.ErrorMessage) ? "Error consultando filas a sincronizar" : candidates.ErrorMessage
                    };
                }

                var ids = candidates.Data?.Select(x => x.IdRespuestaRadicado).Where(x => x > 0).Distinct().ToList() ?? [];
                if (ids.Count == 0)
                {
                    return new UpdateIdTareaWfResult { Success = true, RowsAffected = 0 };
                }

                var totalUpdated = 0;
                foreach (var idRespuesta in ids)
                {
                    var updateOptions = new QueryOptions
                    {
                        TableName = "ra_respuesta_radicado",
                        DefaultAlias = defaultDbAlias.Trim(),
                        Filters = new Dictionary<string, object>
                        {
                            ["ID_RESPUESTA_RADICADO"] = idRespuesta
                        },
                        ReglasValidacionCampo = new Dictionary<string, object>
                        {
                            ["ID_TAREA_WF"] = idTareaWf
                        },
                        CampoParameterRegla =
                        [
                            new CampoParameterRegla
                            {
                                Nombre = "ID_TAREA_WF",
                                CampoTipo = new CampoTipo
                                {
                                    Tipo = "bigint",
                                    EsUnico = false
                                }
                            }
                        ]
                    };

                    var updateResult = await _dapperCrudEngine.UpdateDynamicWithValidationAsync(updateOptions, nameof(ActualizaIdTareaWfPorRadicadoAsync));
                    if (!updateResult.Success)
                    {
                        return new UpdateIdTareaWfResult
                        {
                            Success = false,
                            RowsAffected = totalUpdated,
                            ErrorMessage = string.IsNullOrWhiteSpace(updateResult.ErrorMessage) ? "Error sincronizando ID_TAREA_WF" : updateResult.ErrorMessage
                        };
                    }

                    totalUpdated += updateResult.TotalRecords.GetValueOrDefault(0);
                }

                _logger.LogInformation(
                    "ActualizaIdTareaWfPorRadicado: idTareaWf={IdTareaWf} radicado={Radicado} alias={Alias} rowsAffected={RowsAffected}",
                    idTareaWf,
                    radicadoTrimmed,
                    defaultDbAlias.Trim(),
                    totalUpdated);

                return new UpdateIdTareaWfResult { Success = true, RowsAffected = totalUpdated };
            }
            catch (Exception ex)
            {
                return new UpdateIdTareaWfResult
                {
                    Success = false,
                    RowsAffected = 0,
                    ErrorMessage = ex.Message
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
