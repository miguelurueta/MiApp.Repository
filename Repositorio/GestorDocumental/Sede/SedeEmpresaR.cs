using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.GestorDocumental.Sede;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Sede
{
    public interface ISedeEmpresaR
    {
        Task<AppResponses<IdSedeNombreDto>> RetornaIdNombreSedeEmpresa(
            int idUsuarioRadicador,
            string defaultDbAlias);
    }

    public class SedeEmpresaR : ISedeEmpresaR
    {
        private readonly IDapperCrudEngine _daperCrudEngine;

        public SedeEmpresaR(IDapperCrudEngine daperCrudEngine)
        {
            _daperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Fecha 2026-03-06
        /// Migración de: Retorna_Id_Nombre_sede_Empresa (VB)
        /// </summary>
        public async Task<AppResponses<IdSedeNombreDto>> RetornaIdNombreSedeEmpresa(
            int idUsuarioRadicador,
            string defaultDbAlias)
        {
            try
            {
                var options = new QueryOptions
                {
                    TableName = "usuario_radicador AS ur",
                    Columns =
                    [
                        "se.ID_SEDES_EMPRESA AS IdSede",
                        "se.NOMBRE_SEDE AS NombreSede"
                    ],
                    Joins =
                    [
                        "INNER JOIN sedes_empresa AS se ON (se.EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA = ur.EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA AND se.ID_SEDES_EMPRESA = ur.SEDES_EMPRESA_ID_SEDES_EMPRESA)"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        { "id_usuario", idUsuarioRadicador }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var queryResult = await _daperCrudEngine.GetAllAsync<IdSedeNombreDto>(options);
                if (queryResult.Success && queryResult.Data != null && queryResult.Data.Any())
                {
                    return new AppResponses<IdSedeNombreDto>
                    {
                        success = true,
                        message = "YES",
                        data = queryResult.Data.First(),
                        errors = []
                    };
                }

                return new AppResponses<IdSedeNombreDto>
                {
                    success = false,
                    message = $"Imposible encontrar id sede nombre sede del id usuario radicador ({idUsuarioRadicador})",
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Field",
                            Field = "idUsuarioRadicador",
                            Message = "No se encontró sede asociada al usuario radicador."
                        }
                    ]
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<IdSedeNombreDto>
                {
                    success = false,
                    message = "Inconsistencia funcion RetornaIdNombreSedeEmpresa " + ex.Message,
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
    }
}
