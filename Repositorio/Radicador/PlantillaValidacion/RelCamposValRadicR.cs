
using MiApp.Models.Models.Radicacion.PlantillaValidacion;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaValidacion
{
    // ============================
    // INTERFAZ
    // ============================
    public interface IRelCamposValRadicR
    {
        Task<AppResponse<List<RelCamposValRadic>>>
            SolicitaRelCamposValRadic(int IdScript, string defaultDbAlias);
    }

    // ============================
    // IMPLEMENTACIÓN
    // ============================
    public class RelCamposValRadicR : IRelCamposValRadicR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public RelCamposValRadicR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Solicita la estructura de campos relacionados de la plantilla de radicación
        /// con la plantilla de validación (campos fuente y destino).
        /// 2025-11-22
        /// Ing. Miguel Angel Urueta Miranda
        /// </summary>
        public async Task<AppResponse<List<RelCamposValRadic>>>
            SolicitaRelCamposValRadic(int IdScript, string defaultDbAlias)
        {
            try
            {
                var opciones = new QueryOptions
                {
                    TableName = "rel_campos_val_radic",
                    DefaultAlias = defaultDbAlias,
                    Filters = new Dictionary<string, object>
                    {
                        { "Script_actividades_Id_Script", IdScript }
                    }
                };

                var resultadoD = await _DaperCrudEngine
                    .GetAllAsync<RelCamposValRadic>(opciones);

                if (resultadoD == null || resultadoD.Data == null || resultadoD.Data.Any())
                {
                    return new AppResponse<List<RelCamposValRadic>>
                    {
                        Success = true,
                        Message = "NO_RECORD_FOUND",
                        Data = new List<RelCamposValRadic>()
                    };
                }

                return new AppResponse<List<RelCamposValRadic>>
                {
                    Success = true,
                    Message = "YES",
                    ErrorMessage = "YES",
                    Data = resultadoD.Data.ToList(),
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<RelCamposValRadic>>
                {
                    Success = false,
                    Message = "Error al consultar los registros",
                    ErrorMessage = ex.Message,
                    Data = new List<RelCamposValRadic>(),
                    Meta = null
                };
            }
        }
    }
}

