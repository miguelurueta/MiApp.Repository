using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using MiApp.DTOs.DTOs.Radicacion.PlatillaRadicado;
namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado
{
    public interface IPermisosPlantillaR
    {
        Task<AppResponse<List<PlantillaRadicadoDTO>>> SolicitaPlantillasRadicadoPermitidasUsuarioRadicador(int idUsuarioRadicador, string defaultDbAlias);
    }

    public class PermisosPlantillaR : IPermisosPlantillaR
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public PermisosPlantillaR(IDapperCrudEngine daperCrudEngine)
        {
            _dapperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Consulta plantillas de radicación permitidas a un usuario radicador.
        /// Ing: Miguel Angel Urueta Miranda
        /// Fecha: 2025-10-28
        /// </summary>
        /// <summary>
        /// Consulta plantillas de radicación permitidas a un usuario radicador.
        /// Ing: Miguel Angel Urueta Miranda
        /// Fecha: 2025-10-28
        /// </summary>
        public async Task<AppResponse<List<PlantillaRadicadoDTO>>> SolicitaPlantillasRadicadoPermitidasUsuarioRadicador(
            int idUsuarioRadicador,
            string defaultDbAlias)
        {
            var resultado = new QueryResult<PlantillaRadicadoDTO>();

            try
            {
                // 🔹 Filtros dinámicos
                var filters = new Dictionary<string, object>
        {
            { "pp.Usuario_Radicador_id_usuario", idUsuarioRadicador }
        };

                // 🔹 Columnas requeridas
                var columnas = new List<string>
        {
            "PP.System_Plantilla_Radicado_id_Plantilla",
            "SPR.NOMBRE_PLANTILLA_RADICADO",
            "SPR.TIPO_PLANTILLA",
            "PP.Permiso_Radicado",
            "PP.Permiso_Consulta"
        };

                // 🔹 Joins requeridos
                var joins = new List<string>
        {
            "INNER JOIN system_plantilla_radicado AS spr ON (spr.id_plantilla = pp.system_plantilla_Radicado_id_plantilla)"
        };

                // 🔹 Opciones de consulta DAPER
                var queryOptions = new QueryOptions
                {
                    TableName = "permisos_plantilla pp",
                    Filters = filters,
                    Columns = columnas,
                    Joins = joins,
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField { Column = "SPR.NOMBRE_PLANTILLA_RADICADO", Direction = "ASC" }
            },
                    DefaultAlias = defaultDbAlias
                };

                // 🔥 Consulta fuertemente tipada
                resultado = await _dapperCrudEngine.GetAllAsync<PlantillaRadicadoDTO>(queryOptions);

                // 🔹 Validación de retorno
                if (resultado.Success && resultado.Data != null && resultado.Data.Any())
                {
                    return new AppResponse<List<PlantillaRadicadoDTO>>
                    {
                        Success = true,
                        Message = "YES",
                        ErrorMessage = "YES",
                        Data = resultado.Data.ToList(),
                        Meta = AppMetaBuilder.Build(resultado, 1, 1,
                            "PermisosPlantillaR.SolicitaPlantillasRadicadoPermitidasUsuarioRadicador", "")
                    };
                }

                // ✔ Cuando NO hay registros, comportamiento normal
                return new AppResponse<List<PlantillaRadicadoDTO>>
                {
                    Success = true,
                    Message = "NO_RECORD_FOUND",
                    ErrorMessage = "NO_RECORD_FOUND",
                    Data = new List<PlantillaRadicadoDTO>(), // ahora NO ROMPE
                    Meta = null
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<PlantillaRadicadoDTO>>
                {
                    Success = false,
                    Message = "Error general consultando plantillas de radicación permitidas.",
                    ErrorMessage = ex.Message,
                    Data = new List<PlantillaRadicadoDTO>(),
                    Meta = AppMetaBuilder.Build(resultado, 1, 1,
                        "PermisosPlantillaR.SolicitaPlantillasRadicadoPermitidasUsuarioRadicador", "")
                };
            }
        }

        //public async Task<AppResponse<object>> SolicitaPlantillasRadicadoPermitidasUsuarioRadicador(
        //    int idUsuarioRadicador,
        //    string defaultDbAlias)
        //{
        //    var resultado = new QueryResult<object>();

        //    try
        //    {
        //        // 🔹 Filtros dinámicos
        //        var filters = new Dictionary<string, object>
        //        {
        //            { "pp.Usuario_Radicador_id_usuario", idUsuarioRadicador }
        //        };

        //        // 🔹 Columnas requeridas
        //        var columnas = new List<string>
        //        {
        //            "PP.System_Plantilla_Radicado_id_Plantilla",
        //            "SPR.NOMBRE_PLANTILLA_RADICADO",
        //            "SPR.TIPO_PLANTILLA",
        //            "PP.Permiso_Radicado",
        //            "PP.Permiso_Consulta"
        //        };

        //        // 🔹 Joins requeridos
        //        var joins = new List<string>
        //        {
        //            "INNER JOIN system_plantilla_radicado AS spr ON (spr.id_plantilla = pp.system_plantilla_Radicado_id_plantilla)"
        //        };

        //        // 🔹 Opciones de consulta DAPER
        //        var queryOptions = new QueryOptions
        //        {
        //            TableName = "permisos_plantilla pp",
        //            Filters = filters,
        //            Columns = columnas,
        //            Joins = joins,
        //            OrderByFields = new List<OrderByField>
        //            {
        //                new OrderByField { Column = "SPR.NOMBRE_PLANTILLA_RADICADO", Direction = "ASC" }
        //            },
        //            DefaultAlias = defaultDbAlias
        //        };

        //        // 🔥 Consulta fuertemente tipada
        //        resultado = await _dapperCrudEngine.GetAllAsync<object>(queryOptions);

        //        // 🔹 Validación de retorno
        //        if (resultado.success && resultado.data != null && resultado.data.Any())
        //        {
        //            return new AppResponse<object>
        //            {
        //                success = true,
        //                message = "YES",
        //                ErrorMessage = "YES",
        //                data = resultado.data,
        //                meta = AppMetaBuilder.Build(resultado, 1, 1,
        //                    "PermisosPlantillaR.SolicitaPlantillasRadicadoPermitidasUsuarioRadicador", "")
        //            };
        //        }
        //        else
        //        {
        //            // ✔ Cuando NO hay registros, NO es error. Es comportamiento normal.
        //            return new AppResponse<object>
        //            {
        //                success = true,
        //                message = "NO_RECORD_FOUND",
        //                ErrorMessage = "NO_RECORD_FOUND",
        //                data = null,
        //                meta = null
        //            };
        //        }
        //    }
        //    catch (Exception ex)
        //    {
        //        return new AppResponse<object>
        //        {
        //            success = false,
        //            message = "Error general consultando plantillas de radicación permitidas.",
        //            ErrorMessage = ex.message,
        //            data = null,
        //            meta = AppMetaBuilder.Build(resultado, 1, 1,
        //                "PermisosPlantillaR.SolicitaPlantillasRadicadoPermitidasUsuarioRadicador", "")
        //        };
        //    }
        //}
    }
}

