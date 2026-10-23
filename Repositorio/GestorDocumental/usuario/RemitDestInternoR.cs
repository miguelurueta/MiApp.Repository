using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.General;
using MiApp.DTOs.DTOs.GestorDocumental.usuario;
using MiApp.DTOs.DTOs.Radicacion.Tramite;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestorDocumental.usuario;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using MiApp.Repository.Repositorio.DataAccess;
using System.Collections.Generic;
namespace MiApp.Services.Service.Usuario
{
    public interface IRemitDestInternoR
    {
        Task<AppResponses<RemitDestInterno>> SolicitaEstructuraUserGestion(
            string user,
            string defaultDbAlias);
        Task<AppResponses<RemitDestInterno>> SolicitaEstructuraIdUsuarioGestion(
            int idUsuarioGestion,
            string defaultDbAlias);

        Task<AppResponses<RemitDestInterno>> SolicitaEstructuraIdUsuarioGestion(
            int idUsuarioGestion,
            string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic);
        Task<AppResponse<RemitDestInterno>> SolicitaRelacionUsuarioDocuarchiGestion(
            int IdUsuarioDocuarchi,
            string defaultDbAlias);
        Task<AppResponses<NombreAreaRemitdestDto>> SolicitaIdAreaNombreAreaDestinatario(
            int idUsuarioDestinatario,
            string defaultDbAlias);
        Task<AppResponse<List<rowTomSelect>>> SolicitaAutoCompleteDestinatarioRestriccion(
            parameterRestricionDestinatario param,
            int IdUsuarioGestionRadicado, 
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
        public async Task<AppResponses<RemitDestInterno>> SolicitaEstructuraUserGestion(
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
                    return new AppResponses<RemitDestInterno>
                    {
                        success = true,
                        message = "YES",
                        data = resultadoD.Data?.FirstOrDefault(),
                        errors =[] 
                    };
                }
                else

                {
                    return new AppResponses<RemitDestInterno>
                    {
                        success = false,
                        message = $"Usuario no registrado ({user})" + resultadoD.Message,
                        errors = [ 
                            new AppError { 
                                Type = "Field", 
                                Message = "Imposible encontrar la estructura del usuario de gestión." + resultadoD.Message,
                                Field = "Login_Usuario"
                            }
                        ] ,
                        data = null
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponses<RemitDestInterno>
                {
                    success = false,
                    message = "Error consultando usuario gestión. " + ex.Message,
                    errors = [
                         new AppError {
                            Type = "Exception",
                            Message = ex.Message
                         }
                        ],
                    data = null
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
        public async Task<AppResponses<RemitDestInterno>> SolicitaEstructuraIdUsuarioGestion(
            int idUsuarioGestion,
            string defaultDbAlias)
            => await SolicitaEstructuraIdUsuarioGestion(idUsuarioGestion, defaultDbAlias, null);

        public async Task<AppResponses<RemitDestInterno>> SolicitaEstructuraIdUsuarioGestion(
            int idUsuarioGestion,
            string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic)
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
                if (!resultadoD.Success) diagnostic?.Capture("read-da-user", resultadoD.Cause);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponses<RemitDestInterno>
                    {
                        success = true,
                        message = "YES",
                        data = resultadoD.Data?.FirstOrDefault(),
                        errors = []
                    };
                }
                else
                {
                    return new AppResponses<RemitDestInterno>
                    {
                        success = false,
                        message = $"Imposible encontrar la estructura del usuario de gestión ({idUsuarioGestion})",
                        errors = [ new AppError {
                            Type = "Field",
                            Message = "Imposible encontrar la estructura del usuario de gestión." + resultadoD.Message,
                            Field = "id_Remit_Dest_Int"
                        }],
                        data = null
                    };
                }
            }
            catch (Exception ex)
            {
                diagnostic?.Capture("read-da-user", ex);
                return new AppResponses<RemitDestInterno>
                {
                    success = false,
                    message = "Error consultando usuario gestión. " + ex.Message,
                    errors = [  
                         new AppError {
                            Type = "Exception",
                            Message = ex.Message
                         }
                    ],
                    data = null
                };
            }
        }
        /// <summary>
        /// Fecha 2026-02-18
        /// Ing. Miguel Angel Urueta Miranda
        /// </summary>
        /// <param name="IdUsuarioDocuarchi"></param>
        /// <param name="defaultDbAlias"></param>
        /// <returns></returns>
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

        /// <summary>
        /// Fecha 2026-03-06
        /// Migración de: Solicita_id_area_nombre_area_destinatario (VB)
        /// </summary>
        /// <param name="idUsuarioDestinatario"></param>
        /// <param name="defaultDbAlias"></param>
        /// <returns></returns>
        public async Task<AppResponses<NombreAreaRemitdestDto>> SolicitaIdAreaNombreAreaDestinatario(
            int idUsuarioDestinatario,
            string defaultDbAlias)
        {
            try
            {
                var options = new QueryOptions
                {
                    TableName = "remit_dest_interno AS rdi",
                    Columns =
                    [
                        "adr.Codigo_Area AS IdArea",
                        "adr.nombre_area AS NombreArea",
                        "rdi.Cargo_Remite AS CargoRemite",
                        "rdi.Nombre_Remitente AS NombreRemitente"
                    ],
                    Joins =
                    [
                        "INNER JOIN areas_depart_radicacion AS adr ON (adr.Codigo_Area = rdi.Areas_Dep_Radicacion_id_Areas_Dep)"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        { "id_Remit_Dest_Int", idUsuarioDestinatario }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<NombreAreaRemitdestDto>(options);
                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponses<NombreAreaRemitdestDto>
                    {
                        success = true,
                        message = "YES",
                        data = resultadoD.Data.First(),
                        errors = []
                    };
                }

                return new AppResponses<NombreAreaRemitdestDto>
                {
                    success = false,
                    message = $"Imposible encontrar el area del (remitente o destinatario interno) codigo ({idUsuarioDestinatario}), por favor asigne una área o contacte a su administrador",
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Field",
                            Field = "idUsuarioDestinatario",
                            Message = "No se encontró área asociada al destinatario interno."
                        }
                    ]
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<NombreAreaRemitdestDto>
                {
                    success = false,
                    message = "Inconsistencia funcion SolicitaIdAreaNombreAreaDestinatario " + ex.Message,
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        public async Task<AppResponse<List<rowTomSelect>>> SolicitaAutoCompleteDestinatarioRestriccion(parameterRestricionDestinatario param, int IdUsuarioGestionRadicado, string defaultDbAlias)
        {
            try
            {
                // ============================================================
                // VALIDACIÓN INICIAL
                // ============================================================
                //if (string.IsNullOrWhiteSpace(param.ValueAuto))
                //{
                //    return new AppResponse<List<rowTomSelect>>
                //    {
                //        Success = true,
                //        Message = "YES",
                //        Data = new List<rowTomSelect>
                //{
                //    new rowTomSelect
                //    {
                //        idValue = -1,
                //        texValue = ""
                //    }
                //},
                //        Meta = null
                //    };
                //}

                // ============================================================
                // CONFIGURACIÓN DE QUERYOPTIONS
                // ============================================================
                var options = new QueryOptions
                {
                    TableName = "remit_dest_interno AS pdi",
                    UseLikeOperator = true,
                    UseOrOperator = true,
                    Limit = 10,
                    DefaultAlias = defaultDbAlias
                };

                var columnasSelect = new List<string>
               {
                   "pdi.id_Remit_Dest_Int" 
                };
                columnasSelect.Add("pdi.Nombre_Remitente");
                columnasSelect.Add("pdi.Cargo_Remite");
                columnasSelect.Add("pdi.Login_Usuario");
                // Incluimos fecha_limite_acceso en el SELECT para validarla
                columnasSelect.Add("pdi.fecha_limite_acceso");

                options.Columns = columnasSelect;

                // ============================================================
                // JOINS según restricción
                // ============================================================
                if (param.CDeRelacionEstadoRetriccionDto.IdTipoRestriccion > 0)
                {
                    switch (param.CDeRelacionEstadoRetriccionDto.IdTipoRestriccion)
                    {
                        case 1:
                            options.Joins = new List<string>
                    {
                        $"INNER JOIN ra_restri_usuarios_vinculados_restriccion AS rrru ON rrru.remit_dest_interno_id_Remit_Dest_Int = pdi.{"id_Remit_Dest_Int"}",
                        $"INNER JOIN ra_restri_relacion_tramite AS rrrt ON rrrt.ra_restri_dest_interno_IdRestriTipoDestInterno = rrru.ra_restri_dest_interno_IdRestriTipoDestInterno " +
                        $"AND rrrt.ra_restri_dest_interno_IdRestriTipoDestInterno = {param.CDeRelacionEstadoRetriccionDto.IdRestriTipoDestInterno}"
                    };
                            break;

                        case 2:
                            options.Joins = new List<string>
                    {
                        $"INNER JOIN ra_restri_usuarios_vinculados_restriccion AS rrru ON rrru.remit_dest_interno_id_Remit_Dest_Int = pdi.{"id_Remit_Dest_Int"}",
                        $"INNER JOIN ra_restri_relacion_tramite AS rrrt ON rrrt.ra_restri_dest_interno_IdRestriTipoDestInterno = rrru.ra_restri_dest_interno_IdRestriTipoDestInterno " +
                        $"AND rrrt.ra_restri_dest_interno_IdRestriTipoDestInterno = {param.CDeRelacionEstadoRetriccionDto.IdRestriTipoDestInterno}",
                        $"INNER JOIN ra_restri_relacion_usuarios_vinculados_restricion AS rrv ON rrv.ra_restri_usuarios_vinculados_restriccion_idra_restri_usuarios = " +
                        $"rrru.idra_restri_usuarios_vinculados AND rrv.remit_dest_interno_id_Remit_Dest_Int = {IdUsuarioGestionRadicado}"
                    };
                            break;
                    }
                } 
                // ============================================================
                // FILTROS
                // ============================================================
                var filtrosOr = new Dictionary<string, object>();
                if (param.CDeRelacionEstadoRetriccionDto.IdTipoRestriccion == 0)
                {
                    if (param.ValueAuto != "*.*")
                    {

                        filtrosOr.Add("Nombre_Remitente", param.ValueAuto);
                        filtrosOr.Add("Cargo_Remite", param.ValueAuto);
                        filtrosOr.Add("Login_Usuario", param.ValueAuto);
                    }
                }
                options.Filters = filtrosOr;
                options.RawConditions = new List<string> { "and (pdi.Estado_Usuario = 1) and (pdi.estado_radicacion_correspondencia = 1)" };

                // ============================================================
                // EJECUCIÓN DE CONSULTA
                // ============================================================
                var resultadoD = await _DaperCrudEngine.GetAllAsync<object>(options);
                if (resultadoD == null || !resultadoD.Success)
                {
                    return new AppResponse<List<rowTomSelect>>
                    {
                        Success = false,
                        Message = resultadoD != null ? resultadoD.Message : "Error al ejecutar la consulta",
                        ErrorMessage = resultadoD != null ? resultadoD.ErrorMessage : "Sin detalles",
                        Data = new List<rowTomSelect>(),
                        Meta = null
                    };
                }

                // ============================================================
                // PROCESAMIENTO DE RESULTADOS con validación de fecha_limite_acceso
                // ============================================================
                var lista = new List<rowTomSelect>();
                const string separador = " - ";
                foreach (IDictionary<string, object> row in resultadoD.Data)
                {
                    // Validación de fecha_limite_acceso
                    if (row.ContainsKey("fecha_limite_acceso") && row["fecha_limite_acceso"] != null)
                    {
                        var rawFecha = row["fecha_limite_acceso"].ToString();
                        if (!string.IsNullOrWhiteSpace(rawFecha) && DateTime.TryParse(rawFecha, out var fechaLimite))
                        {
                            if (DateTime.Now > fechaLimite)
                            {
                                // Si la fecha actual supera la fecha límite, se omite este usuario
                                continue;
                            }
                        }
                    }

                    int idVal = -1;
                    var texParts = new List<string>();
                    if (row.ContainsKey("id_Remit_Dest_Int") && row["id_Remit_Dest_Int"] != null)
                    {
                        var rawValue = row["id_Remit_Dest_Int"].ToString();
                        if (!string.IsNullOrWhiteSpace(rawValue) && int.TryParse(rawValue, out var parsed))
                        {
                            idVal = parsed;
                        }
                    }
                    var campos = new[]
                           {
                              new CamposTomList
                            {
                                NameCampo = "Nombre_Remitente",
                                NombreCampoTomList = "Nombre_Remitente"
                             },
                              new CamposTomList
                              {
                                 NameCampo = "Cargo_Remite",
                                 NombreCampoTomList = "Cargo_Remite"
                             }
                              ,
                              new CamposTomList
                              {
                                 NameCampo = "Login_Usuario",
                                 NombreCampoTomList = "Login_Usuario"
                             }
                    };
                    
                    if (campos != null && campos.Length > 0)
                    {
                        foreach (var campo in campos)
                        {
                            var nombreColumna = campo.NombreCampoTomList;
                            if (row.ContainsKey(nombreColumna) && row[nombreColumna] != null)
                            {
                                var val = row[nombreColumna];
                                if (val is DateTime dt)
                                    texParts.Add(dt.ToString("yyyy-MM-dd"));
                                else
                                    texParts.Add(val.ToString());
                            }
                        }
                    }
                    else if (row.ContainsKey("Nombre_Remitente") && row["Nombre_Remitente"] != null)
                    {
                        texParts.Add(row["Nombre_Remitente"].ToString() ?? "");
                    }

                    lista.Add(new rowTomSelect
                    {
                        idValue = idVal,
                        texValue = string.Join(separador, texParts)
                    });
                }

                // ============================================================
                // CONTROL DE RESULTADOS VACÍOS
                // ============================================================
                if (lista == null || lista.Count == 0)
                {
                    return new AppResponse<List<rowTomSelect>>
                    {
                        Success = true,
                        Message = "YES",
                        Data = new List<rowTomSelect>
                {
                    new rowTomSelect
                    {
                        idValue = -1,
                        texValue = ""
                    }
                }
                    };
                }

                // ============================================================
                // RETORNO FINAL
                // ============================================================
                return new AppResponse<List<rowTomSelect>>
                {
                    Success = true,
                    Message = "YES",
                    ErrorMessage = "YES",
                    Data = lista
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<rowTomSelect>>
                {
                    Success = false,
                    Message = "Error ejecutando función SolicitaAutoCompleteDestinatarioRestriccion",
                    ErrorMessage = ex.Message,
                    Data = new List<rowTomSelect>(),
                    Meta = null
                };
            }
        }
    }


}
