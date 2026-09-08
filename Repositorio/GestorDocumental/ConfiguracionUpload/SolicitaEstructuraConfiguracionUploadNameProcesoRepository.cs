using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestorDocumental.ConfiguracionUpload;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.ConfiguracionUpload
{
    /// <summary>
    /// Repository para consultar ra_config_upload_gestion filtrando solo por NAME_PROCESO.
    /// </summary>
    public interface ISolicitaEstructuraConfiguracionUploadNameProcesoRepository
    {
        Task<AppResponses<List<RaConfiguracionUploadModel>>> SolicitaEstructuraConfiguracionUploadNameProcesoAsync(string nameProceso, string defaultDbAlias);
    }

    public sealed class SolicitaEstructuraConfiguracionUploadNameProcesoRepository : ISolicitaEstructuraConfiguracionUploadNameProcesoRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public SolicitaEstructuraConfiguracionUploadNameProcesoRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponses<List<RaConfiguracionUploadModel>>> SolicitaEstructuraConfiguracionUploadNameProcesoAsync(string nameProceso, string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (string.IsNullOrWhiteSpace(nameProceso))
                {
                    return Validation("nameProceso", "NameProceso requerido");
                }

                var queryOptions = new QueryOptions
                {
                    TableName = "ra_config_upload_gestion",
                    RawSelect = string.Join(", ",
                    [
                        "ID_CONFIG_UPLOAD_GESTION AS IdConfigUploadGestion",
                        "EXTENSION_UPLOAD AS ExtensionUpload",
                        "LENG_UPLOAD AS LengUpload",
                        "NAME_PROCESO AS NameProceso",
                        "ESTADO_PROCESO AS EstadoProceso"
                    ]),
                    Filters = new Dictionary<string, object>
                    {
                        ["NAME_PROCESO"] = nameProceso.Trim()
                    },
                    DefaultAlias = defaultDbAlias.Trim()
                };

                var queryResult = await _dapperCrudEngine.GetAllAsync<RaConfiguracionUploadModel>(queryOptions);
                if (queryResult == null || !queryResult.Success)
                {
                    return new AppResponses<List<RaConfiguracionUploadModel>>
                    {
                        success = false,
                        message = "Error consultando ra_config_upload_gestion: " + (queryResult?.Message ?? "Sin respuesta de base de datos"),
                        data = [],
                        errors =
                        [
                            new AppError
                            {
                                Type = "Solicitud",
                                Field = "defaultDbAlias",
                                Message = queryResult?.Message ?? "Sin respuesta de base de datos"
                            }
                        ]
                    };
                }

                var rows = queryResult.Data?.ToList() ?? [];
                if (rows.Count == 0)
                {
                    return new AppResponses<List<RaConfiguracionUploadModel>>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = [],
                        errors = []
                    };
                }

                return new AppResponses<List<RaConfiguracionUploadModel>>
                {
                    success = true,
                    message = "YES",
                    data = rows,
                    errors = []
                };
            }
            catch
            {
                return new AppResponses<List<RaConfiguracionUploadModel>>
                {
                    success = false,
                    message = "Inconsistencia general al consultar ra_config_upload_gestion",
                    data = [],
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "defaultDbAlias",
                            Message = "Error interno consultando configuracion upload"
                        }
                    ]
                };
            }
        }

        private static AppResponses<List<RaConfiguracionUploadModel>> Validation(string field, string message)
        {
            return new AppResponses<List<RaConfiguracionUploadModel>>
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
