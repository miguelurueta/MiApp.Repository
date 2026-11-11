using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.Tramite;

public interface ITotalDiasVencimientoTramiteRepository
{
    /// <summary>Consulta los días configurados de un trámite dentro de la plantilla indicada, conservando la firma existente.</summary>
    /// <param name="idPlantilla">Identidad operativa resuelta por backend.</param>
    /// <param name="idTipoTramite">Trámite que debe pertenecer a esa plantilla.</param>
    /// <param name="defaultDbAlias">Alias autenticado de la consulta.</param>
    /// <returns>Días disponibles y metadata interna de pertenencia; cero días no implica por sí solo ausencia de trámite.</returns>
    Task<AppResponses<int>> SolicitaTotalDiasVencimientoTramite(int idPlantilla, int idTipoTramite, string defaultDbAlias);
}

public interface ITotalDiasVencimientoTramiteConDiagnostico : ITotalDiasVencimientoTramiteRepository
{
    /// <summary>Consulta días y pertenencia preservando la causa interna de un resultado fallido o excepción.</summary>
    /// <param name="idPlantilla">Plantilla operativa validada.</param>
    /// <param name="idTipoTramite">Trámite recibido en el contrato existente.</param>
    /// <param name="defaultDbAlias">Alias autenticado que delimita la consulta.</param>
    /// <param name="diagnostico">Captura interna de causa, que no se publica como objeto.</param>
    /// <returns>Días y pertenencia internos o error controlado sin mensajes crudos del proveedor.</returns>
    Task<AppResponses<int>> ConsultarDiasVencimientoConDiagnosticoAsync(
        int idPlantilla, int idTipoTramite, string defaultDbAlias, DatabaseOperationDiagnostics diagnostico);
}

public sealed class TotalDiasVencimientoTramiteRepository : ITotalDiasVencimientoTramiteConDiagnostico
{
    private readonly IDapperCrudEngine _dapperCrudEngine;

    /// <summary>Recibe el motor existente para consultar la relación persistida entre trámite y plantilla.</summary>
    /// <param name="dapperCrudEngine">Motor de consultas parametrizadas por contexto autenticado.</param>
    public TotalDiasVencimientoTramiteRepository(IDapperCrudEngine dapperCrudEngine)
        => _dapperCrudEngine = dapperCrudEngine;

    /// <summary>Conserva la firma pública C# existente delegando en la variante que distingue pertenencia y días.</summary>
    /// <param name="idPlantilla">Identidad operativa validada por backend.</param>
    /// <param name="idTipoTramite">Trámite que se busca dentro de esa plantilla.</param>
    /// <param name="defaultDbAlias">Alias autenticado de la consulta.</param>
    /// <returns>Días y metadata de pertenencia o fallo seguro, conservando el cero legítimo.</returns>
    public Task<AppResponses<int>> SolicitaTotalDiasVencimientoTramite(int idPlantilla, int idTipoTramite, string defaultDbAlias)
        => ConsultarDiasVencimientoConDiagnosticoAsync(idPlantilla, idTipoTramite, defaultDbAlias, new DatabaseOperationDiagnostics());

    /// <summary>Consulta la relación exacta; diferencia una fila con cero días de la ausencia de trámite para esa plantilla.</summary>
    /// <param name="idPlantilla">Plantilla operativa resuelta por el selector.</param>
    /// <param name="idTipoTramite">Trámite del contrato existente.</param>
    /// <param name="defaultDbAlias">Alias autenticado que delimita los datos.</param>
    /// <param name="diagnostico">Captura interna de la causa primaria disponible.</param>
    /// <returns>Días con bandera interna de pertenencia, o fallo seguro con etapa real de consulta.</returns>
    public async Task<AppResponses<int>> ConsultarDiasVencimientoConDiagnosticoAsync(
        int idPlantilla, int idTipoTramite, string defaultDbAlias, DatabaseOperationDiagnostics diagnostico)
    {
        if (string.IsNullOrWhiteSpace(defaultDbAlias) || idPlantilla <= 0 || idTipoTramite <= 0)
            return CrearFalloConsultaTramite("TRAMITE_CONTEXTO_INVALIDO", "No fue posible validar el contexto del trámite.");
        try
        {
            var opciones = new QueryOptions
            {
                TableName = "tipo_doc_entrante tde",
                Columns = ["tde.numero_dias_vence AS NumeroDiasVence"],
                Filters = new Dictionary<string, object>
                {
                    ["tde.id_Tipo_Doc_Entrante"] = idTipoTramite,
                    ["tde.system_plantilla_radicado_id_plantilla"] = idPlantilla
                },
                DefaultAlias = defaultDbAlias, Limit = 1
            };
            var resultado = await _dapperCrudEngine.GetAllAsync<TotalDiasVencimientoTramiteRow>(opciones);
            if (resultado is null || !resultado.Success)
            {
                diagnostico.Capture("read-da-procedure", resultado?.Cause);
                return CrearFalloConsultaTramite(DiagnosticoConsultasRadicacion.ObtenerCodigoTecnicoProveedor(
                    resultado?.Cause, resultado?.ErrorCode ?? 0, "TRAMITE_CONSULTA_SIN_CAUSA_TECNICA"),
                    "No fue posible consultar los días del trámite.");
            }
            var fila = resultado.Data?.FirstOrDefault();
            return new AppResponses<int>
            {
                success = true, message = fila is null ? "Sin resultados" : "OK",
                data = fila?.NumeroDiasVence ?? 0, errors = [],
                meta = new AppMeta { Metadata = new Dictionary<string, object?> { ["TramitePertenecePlantilla"] = fila is not null } }
            };
        }
        catch (Exception causa)
        {
            diagnostico.Capture("read-da-procedure", causa);
            return CrearFalloConsultaTramite(DiagnosticoConsultasRadicacion.ObtenerCodigoTecnicoProveedor(
                causa, 0, "TRAMITE_CONSULTA_SIN_CAUSA_TECNICA"), "No fue posible consultar los días del trámite.");
        }
    }

    /// <summary>Construye el error de consulta del trámite usando solo textos y códigos controlados.</summary>
    /// <param name="codigoTecnico">Código disponible seguro del proveedor o del contexto.</param>
    /// <param name="detalleSeguro">Descripción controlada sin nombres de tabla, datos ni excepción cruda.</param>
    /// <returns>Fallo de lectura con causa pública segura y mensaje funcional conservado.</returns>
    private static AppResponses<int> CrearFalloConsultaTramite(string codigoTecnico, string detalleSeguro)
    {
        const string codigo = "RADICACION_FECHA_TRAMITE_REPOSITORY_ERROR";
        const string mensaje = "Error consultando dias vencidos del tramite";
        return new AppResponses<int>
        {
            success = false, message = mensaje, data = 0,
            errors = [new AppError { Code = codigo, Field = "IdTipoTramite", Type = "Exception", Message = mensaje, UserMessage = mensaje }],
            meta = new AppMeta { Status = "ERROR", Metadata = new Dictionary<string, object?>
            {
                ["Stage"] = "lookup", ["Operation"] = "read-da-procedure",
                ["TechnicalCode"] = codigoTecnico, ["TechnicalDetail"] = detalleSeguro
            }}
        };
    }
}

public sealed class TotalDiasVencimientoTramiteRow
{
    public int? NumeroDiasVence { get; set; }
}
