
using MiApp.Models.Models.Radicacion.PlantillaValidacion;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;


namespace MiApp.Repository.Repositorio.Radicador.PlantillaValidacion
{
    // ============================
    // INTERFAZ
    // ============================
    public interface IRelacionScriptPlantillaR
    {
        Task<AppResponse<RelacionScriptPlantilla>>
            SolicitaRelacionScriptPlantilla(int IdScript, string defaultAlias);
    }

    // ============================
    // IMPLEMENTACIÓN
    // ============================
    public class RelacionScriptPlantillaR : IRelacionScriptPlantillaR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public RelacionScriptPlantillaR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Solicita la relación de un script con la plantilla de radicación
        /// 2025-11-22
        /// Ing. Miguel Angel Urueta Miranda
        /// </summary>
        public async Task<AppResponse<RelacionScriptPlantilla>>
            SolicitaRelacionScriptPlantilla(int IdScript, string defaultAlias)
        {
            try
            {
                var opciones = new QueryOptions
                {
                    TableName = "relacion_script_plantilla",
                    DefaultAlias = defaultAlias,
                    Filters = new Dictionary<string, object>
                    {
                        { "script_actividades_Id_Script", IdScript }
                    }
                };

                var resultadoD = await _DaperCrudEngine
                    .GetAllAsync<RelacionScriptPlantilla>(opciones);

                if (!resultadoD.Success)
                {
                    return new AppResponse<RelacionScriptPlantilla>
                    {
                        Success = false,
                        Message = "Error consultando scripts de validación",
                        ErrorMessage = resultadoD.ErrorMessage,
                        Data = null,
                        Meta = null
                    };
                }

                // Sin registros
                if (resultadoD.Data == null || !resultadoD.Data.Any())
                {
                    return new AppResponse<RelacionScriptPlantilla>
                    {
                        Success = true,
                        Message = "NO_RECORD_FOUND",
                        Data = null,
                        Meta = null
                    };
                }

                // SingleValue
                return new AppResponse<RelacionScriptPlantilla>
                {
                    Success = true,
                    Message = "YES",
                    Data = resultadoD.Data.First()
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<RelacionScriptPlantilla>
                {
                    Success = false,
                    Message = "Error al obtener relación script-plantilla",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = null
                };
            }
        }
    }
}
