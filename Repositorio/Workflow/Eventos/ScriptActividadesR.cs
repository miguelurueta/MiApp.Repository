
using Dapper;
using MiApp.Models.Models.Workflow.Eventos;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;


namespace MiApp.Repository.Repositorio.Workflow.Eventos
{
    public interface IScriptActividadesR
    {
        Task<AppResponse<List<ScriptActividades>>> SolicitaEventoActvividadWorkflow(int idActividadWorkflow, string defaultDbAlias);

        Task<AppResponse<object>> CompilaEventoActividad(List<ScriptActividades> scriptActividades);
    }

    public class ScriptActividadesR : IScriptActividadesR
    {
        private readonly IDapperCrudEngine _daperCrudEngine;

        public ScriptActividadesR(IDapperCrudEngine daperCrudEngine)
        {
            _daperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Solicita el listado de scripts activos de una actividad workflow
        /// </summary>
        public async Task<AppResponse<List<ScriptActividades>>> SolicitaEventoActvividadWorkflow(
    int idActividadWorkflow,
    string defaultDbAlias)
        {
            QueryResult<ScriptActividades> resultadoD = null;

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "script_actividades",
                    Filters = new Dictionary<string, object>
            {
                { "Listado_Actividades_Workflow_Id_Actividad", idActividadWorkflow },
                { "Estado_Script", "1" }
            },
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField
                {
                    Column = "Listado_Actividades_Workflow_Id_Actividad",
                    Direction = "DESC"
                }
            },
                    DefaultAlias = defaultDbAlias
                };

                // 🔥 Consulta real
                resultadoD = await _daperCrudEngine.GetAllAsync<ScriptActividades>(queryOptions);

                // 🔥 Validar completamente
                if (resultadoD == null ||
                    !resultadoD.Success ||
                    resultadoD.Data == null ||
                    !resultadoD.Data.Any())
                {
                    return new AppResponse<List<ScriptActividades>>
                    {
                        Success = false,
                        Message = "No se encontró ningún script activo para la actividad especificada.",
                        ErrorMessage = resultadoD?.Message ?? "Error desconocido",
                        Data = null};
                }

                // 🔥 Convertir a lista — SIN casts innecesarios
                var lista = resultadoD.Data.ToList();

                return new AppResponse<List<ScriptActividades>>
                {
                    Success = true,
                    Message = "YES",
                    ErrorMessage = "YES",
                    Data = lista,
                    Meta = AppMetaBuilder.Build(resultadoD, 1, 1,
                        "ScriptActividadesR.SolicitaEventoActvividadWorkflow", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<ScriptActividades>>
                {
                    Success = false,
                    Message = "Error consultando evento de actividad workflow.",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }


        /// <summary>
        /// Compila y normaliza los scripts de eventos workflow
        /// </summary>
        public async Task<AppResponse<object>> CompilaEventoActividad(List<ScriptActividades> scriptActividades)
        {
            try
            {
                if (scriptActividades == null || scriptActividades.Count == 0)
                {
                    return new AppResponse<object>
                    {
                        Success = false,
                        Message = "No hay scripts de actividades para compilar.",
                        ErrorMessage = "Lista vacía",
                        Data = null
                    };
                }

                // Crear estructura de eventos esperada
                var eventos = new Dictionary<string, object>
                {
                    { "PREACTUALIZAR", "" },
                    { "ACTUALIZAR", "" },
                    { "FINALIZAR", "" },
                    { "INICIO", "" },
                    { "PREINICIO", "" },
                    { "TOMARTAREA", "" },
                    { "ENLACE", "" },
                    { "PRETERMINARACTIVIDAD", "" },
                    { "TERMINARACTIVIDAD", "" },
                    { "PENDIENTE", "" },
                    { "ADJUNTOS", "" },
                    { "ADJUNTARIMAGENES", "" },
                    { "CREARIMAGENES", "" },
                    { "DEFAULTSCRIPT", "" }
                };

                foreach (var script in scriptActividades)
                {
                    string valor = script.Valor_Script;
                    string nombreEvento = (script.Nombre_Evento ?? "")
                        .Trim()
                        .ToUpper();

                    // Normalizar errores comunes
                    nombreEvento = nombreEvento.Replace("PEDIENTE", "PENDIENTE");
                    nombreEvento = nombreEvento.Replace("ENLASE", "ENLACE");
                    nombreEvento = nombreEvento.Replace("PRETERMINARACTIVIAD", "PRETERMINARACTIVIDAD");

                    // Quitar sufijo -WEB
                    string eventoKey = nombreEvento.Replace("-WEB", "");

                    if (eventos.ContainsKey(eventoKey))
                    {
                        string expresionLimpia = valor?
                            .Replace("Main", eventoKey)
                            .Replace("ï", "'")
                            .Replace("/", "\\") ?? "";

                        eventos[eventoKey] = expresionLimpia;
                    }
                }

                return new AppResponse<object>
                {
                    Success = true,
                    Message = "YES",
                    ErrorMessage = "",
                    Data = eventos
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<object>
                {
                    Success = false,
                    Message = "Error compilando eventos.",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }
    }
}
