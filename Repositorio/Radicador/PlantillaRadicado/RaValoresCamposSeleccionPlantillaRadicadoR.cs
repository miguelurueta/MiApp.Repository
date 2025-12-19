
using MiApp.DTOs.DTOs.General;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado
{
    public interface IRaValoresCamposSeleccionPlantillaRadicadoR
    {
        Task<AppResponse<List<Class_service_ilist_drowlist>>>
            ListaValoresCampoSeleccionPlantillaRadicacion(
                int id_plantilla,
                string Campo_plantilla,
                string defaultDbAlias);
    }
    public class RaValoresCamposSeleccionPlantillaRadicadoR
        : IRaValoresCamposSeleccionPlantillaRadicadoR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public RaValoresCamposSeleccionPlantillaRadicadoR(
            IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Lista los valores de selección de los campos de plantillas de radicación.
        /// 2025-11-07
        /// Ing. Miguel Angel Urueta Miranda
        /// </summary>
        public async Task<AppResponse<List<Class_service_ilist_drowlist>>>
            ListaValoresCampoSeleccionPlantillaRadicacion(
                int IdPlantilla,
                string CampoPlantilla,
                string defaultDbAlias)
        {
            var resultado =
                new QueryResult<Class_service_ilist_drowlist>();

            try
            {
                // ==============================================
                // Configuración de la consulta
                // ==============================================
                var options = new QueryOptions
                {
                    TableName = "ra_valores_campos_seleccion_plantilla_radicado",
                    Columns = new List<string>
                    {
                        "id_valor_campo",
                        "Valor_Campo_Plantilla"
                    },
                    Filters = new Dictionary<string, object>
                    {
                        { "System_Plantilla_Radicado_id_Plantilla", IdPlantilla },
                        { "Campo_Plantilla", CampoPlantilla }
                    },
                    DefaultAlias = defaultDbAlias
                };

                // ==============================================
                // Ejecución del query
                // ==============================================
                var resultadoD =
                    await _DaperCrudEngine
                        .GetAllAsync<RaValoresCamposSeleccionPlantillaRadicado>(options);

                // ==============================================
                // Validación
                // ==============================================
                if (!resultadoD.Success ||
                    resultadoD.Data == null ||
                    resultadoD.Data.Any())
                {
                    return new AppResponse<List<Class_service_ilist_drowlist>>
                    {
                        Success = true,
                        Message = "NO_RECORD_FOUND",
                        Data = new List<Class_service_ilist_drowlist>(),
                        Meta = AppMetaBuilder.Build(
                            resultadoD, 0, 0,
                            "ValidacionR.ListaValoresCampoSeleccionPlantillaRadicacion", "")
                    };
                }

                // ==============================================
                // Mapeo a DropDownList genérico
                // ==============================================
                var lista =
                    new List<Class_service_ilist_drowlist>();

                foreach (var item in resultadoD.Data)
                {
                    lista.Add(
                        new Class_service_ilist_drowlist
                        {
                            id_value = item.Id_valor_campo.ToString(),
                            value_campo = item.Valor_Campo_Plantilla
                        });
                }

                // ==============================================
                // Retorno exitoso
                // ==============================================
                return new AppResponse<List<Class_service_ilist_drowlist>>
                {
                    Success = true,
                    Message = "YES",
                    Data = lista,
                    Meta = AppMetaBuilder.Build(
                        resultadoD, lista.Count, lista.Count,
                        "ValidacionR.ListaValoresCampoSeleccionPlantillaRadicacion", "")
                };
            }
            catch (Exception ex)
            {
                // ==============================================
                // Manejo de excepción controlado
                // ==============================================
                return new AppResponse<List<Class_service_ilist_drowlist>>
                {
                    Success = false,
                    Message = "Error obteniendo valores de campo plantilla radicación",
                    ErrorMessage = ex.Message,
                    Data = new List<Class_service_ilist_drowlist>(),
                    Meta = null
                };
            }
        }
    }
}

