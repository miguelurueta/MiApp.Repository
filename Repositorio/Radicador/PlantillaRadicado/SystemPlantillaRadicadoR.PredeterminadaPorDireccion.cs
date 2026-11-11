using System.Data;
using System.Text.RegularExpressions;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado;

public partial class SystemPlantillaRadicadoR
{
    /// <summary>Consulta la única activa por dirección y comprueba su marca e identidad, sin modificar datos.</summary>
    /// <param name="defaultDbAlias">Alias procedente del contexto autenticado.</param>
    /// <param name="direccion">Dirección documental obligatoria que gobierna la selección.</param>
    /// <param name="diagnostico">Captura interna opcional de causa técnica, nunca serializable.</param>
    /// <returns>Plantilla operativa válida o rechazo seguro con motivo técnico controlado.</returns>
    public Task<AppResponses<SystemPlantillaRadicado>> ConsultarPlantillaPredeterminadaPorDireccionAsync(
        string defaultDbAlias, DireccionPlantillaRadicacion direccion, DatabaseOperationDiagnostics? diagnostico = null)
        => ConsultarSeleccionPredeterminadaAsync(defaultDbAlias, direccion, null, null, null, diagnostico);

    /// <summary>Revalida la misma selección con bloqueo en la conexión y transacción pertenecientes al llamador.</summary>
    /// <param name="defaultDbAlias">Alias autenticado correspondiente a la conexión recibida.</param>
    /// <param name="direccion">Dirección que debe mantenerse vigente durante el alta.</param>
    /// <param name="idPlantillaEsperada">Identidad que no puede sustituirse por otra plantilla operativa.</param>
    /// <param name="conexion">Conexión abierta propiedad del llamador.</param>
    /// <param name="transaccion">Transacción activa que este método no confirma ni revierte.</param>
    /// <param name="diagnostico">Captura interna opcional de causa técnica.</param>
    /// <returns>La plantilla esperada o un rechazo antes de consumo y escritura.</returns>
    public Task<AppResponses<SystemPlantillaRadicado>> RevalidarPlantillaPredeterminadaPorDireccionAsync(
        string defaultDbAlias, DireccionPlantillaRadicacion direccion, int idPlantillaEsperada,
        IDbConnection conexion, IDbTransaction transaccion, DatabaseOperationDiagnostics? diagnostico = null)
        => ConsultarSeleccionPredeterminadaAsync(defaultDbAlias, direccion, idPlantillaEsperada, conexion, transaccion, diagnostico);

    /// <summary>Comparte selección y validaciones entre consulta y revalidación bloqueante sin abrir una segunda conexión.</summary>
    /// <param name="alias">Alias autenticado que delimita los datos.</param>
    /// <param name="direccion">Dirección explícita solicitada.</param>
    /// <param name="idEsperado">Identidad a revalidar; null corresponde a lectura sin transacción.</param>
    /// <param name="conexion">Conexión del llamador para la variante transaccional.</param>
    /// <param name="transaccion">Transacción del llamador para la variante bloqueante.</param>
    /// <param name="diagnostico">Destino interno de la causa disponible.</param>
    /// <returns>Una selección validada o fallo seguro que distingue configuración y proveedor.</returns>
    private async Task<AppResponses<SystemPlantillaRadicado>> ConsultarSeleccionPredeterminadaAsync(
        string alias, DireccionPlantillaRadicacion direccion, int? idEsperado,
        IDbConnection? conexion, IDbTransaction? transaccion, DatabaseOperationDiagnostics? diagnostico)
    {
        var operacion = idEsperado.HasValue ? "revalidate-da-template" : "read-da-template";
        AppResponses<SystemPlantillaRadicado> RechazarSeleccion(string codigo, string detalle, bool proveedor = false)
            => CrearFalloSeleccionPlantilla(codigo, detalle, proveedor, idEsperado.HasValue);
        try
        {
            var tipoPersistido = direccion switch
            {
                DireccionPlantillaRadicacion.Entrante => "RADICACION ENTRANTE",
                DireccionPlantillaRadicacion.Saliente => "RADICACION SALIENTE",
                _ => null
            };
            if (tipoPersistido is null)
                return RechazarSeleccion("PLANTILLA_DIRECCION_INVALIDA", "La dirección documental no está reconocida.");
            if (string.IsNullOrWhiteSpace(alias))
                return RechazarSeleccion("PLANTILLA_CONTEXTO_INVALIDO", "No se pudo resolver el contexto autenticado.");
            if (idEsperado.HasValue && (idEsperado <= 0 || conexion?.State != ConnectionState.Open
                || transaccion?.Connection is null || !ReferenceEquals(transaccion.Connection, conexion)))
                return RechazarSeleccion("PLANTILLA_TRANSACCION_INVALIDA", "La revalidación requiere la conexión y transacción activas del llamador.");

            var opciones = new QueryOptions
            {
                TableName = "system_plantilla_radicado",
                DefaultAlias = alias,
                Limit = 2,
                Filters = new Dictionary<string, object> { ["Estado_Plantilla"] = 1 },
                RawConditions = ["AND UPPER(TRIM(Tipo_Plantilla)) = @direccionPlantilla"],
                RawParameters = new Dictionary<string, object> { ["direccionPlantilla"] = tipoPersistido },
                LockMode = idEsperado.HasValue ? QueryLockMode.ForUpdate : QueryLockMode.None
            };
            var consulta = idEsperado.HasValue
                ? await _DaperCrudEngine.GetAllBeginTransAsync<SystemPlantillaRadicado>(opciones, conexion!, transaccion!, true)
                : await _DaperCrudEngine.GetAllAsync<SystemPlantillaRadicado>(opciones);
            if (consulta is null || !consulta.Success)
            {
                diagnostico?.Capture(operacion, consulta?.Cause);
                var codigo = DiagnosticoConsultasRadicacion.ObtenerCodigoTecnicoProveedor(consulta?.Cause, consulta?.ErrorCode ?? 0, "PLANTILLA_CONSULTA_SIN_CAUSA_TECNICA");
                return RechazarSeleccion(codigo, "No fue posible consultar la configuración de plantillas.", true);
            }

            var activas = consulta.Data?.Take(2).ToArray() ?? [];
            if (activas.Length == 0)
                return RechazarSeleccion("PLANTILLA_SIN_ACTIVA", "No existe una plantilla activa para la dirección solicitada.");
            if (activas.Length > 1)
                return RechazarSeleccion("PLANTILLA_ACTIVAS_MULTIPLES", "Existe más de una plantilla activa para la dirección solicitada.");
            var plantilla = activas[0];
            if (plantilla.Estado_Plantilla != 1 || !string.Equals(plantilla.Tipo_Plantilla?.Trim(), tipoPersistido, StringComparison.OrdinalIgnoreCase))
                return RechazarSeleccion("PLANTILLA_SELECCION_INCOMPATIBLE", "La configuración recibida no corresponde a la dirección y estado solicitados.");
            if (plantilla.util_default_radicado != 1)
                return RechazarSeleccion("PLANTILLA_MARCA_INCOHERENTE", "La única plantilla activa no está marcada como predeterminada.");
            if (plantilla.id_Plantilla <= 0 || string.IsNullOrWhiteSpace(plantilla.Nombre_Plantilla_Radicado)
                || !Regex.IsMatch(plantilla.Nombre_Plantilla_Radicado, "^[A-Za-z0-9_]+$", RegexOptions.CultureInvariant))
                return RechazarSeleccion("PLANTILLA_METADATA_INVALIDA", "La identidad o tabla configurada para la plantilla es inválida.");
            if (idEsperado.HasValue && plantilla.id_Plantilla != idEsperado.Value)
                return RechazarSeleccion("PLANTILLA_SELECCION_CAMBIO", "La selección operativa cambió desde la prevalidación.");

            return new AppResponses<SystemPlantillaRadicado> { success = true, message = "YES", data = plantilla, errors = [] };
        }
        catch (Exception causa)
        {
            diagnostico?.Capture(operacion, causa);
            return RechazarSeleccion(DiagnosticoConsultasRadicacion.ObtenerCodigoTecnicoProveedor(causa, 0, "PLANTILLA_CONSULTA_SIN_CAUSA_TECNICA"),
                "No fue posible consultar la configuración de plantillas.", true);
        }
    }

    /// <summary>Construye únicamente diagnóstico público controlado, separado del mensaje funcional y sin datos del proveedor.</summary>
    /// <param name="codigoTecnico">Código controlado de configuración o código numérico real del proveedor.</param>
    /// <param name="detalleSeguro">Descripción controlada que no contiene SQL, rutas ni información personal.</param>
    /// <param name="falloProveedor">Indica fallo técnico frente a rechazo de configuración.</param>
    /// <param name="revalidacion">Indica lectura bloqueante dentro de la transacción del alta.</param>
    /// <returns>Respuesta fallida que conserva el código funcional y permite proyección/correlación por el servicio.</returns>
    private static AppResponses<SystemPlantillaRadicado> CrearFalloSeleccionPlantilla(
        string codigoTecnico, string detalleSeguro, bool falloProveedor = false, bool revalidacion = false)
    {
        const string codigo = "PLANTILLA_RADICACION_DEFAULT_NOT_FOUND";
        const string mensaje = "No se pudo encontrar la plantilla de radicación por defecto. Por favor, contacte a su administrador.";
        return new AppResponses<SystemPlantillaRadicado>
        {
            success = false,
            message = mensaje,
            data = null!,
            errors = [new AppError { Code = codigo, Field = codigo, Message = mensaje, UserMessage = mensaje,
                Type = falloProveedor ? "Technical" : "NotFound" }],
            meta = new AppMeta
            {
                Status = "ERROR",
                Metadata = new Dictionary<string, object?>
                {
                    ["Stage"] = revalidacion ? "validation" : "lookup", ["Operation"] = revalidacion ? "revalidate-da-template" : "read-da-template",
                    ["TechnicalCode"] = codigoTecnico, ["TechnicalDetail"] = detalleSeguro
                }
            }
        };
    }

}
