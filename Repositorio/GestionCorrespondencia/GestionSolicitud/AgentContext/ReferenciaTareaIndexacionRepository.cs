using System.Text.RegularExpressions;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionSolicitud.AgentContext;

/// <summary>Obtiene la relación candidata de una tarea; el resolutor existente debe acreditar después asignación y estados.</summary>
public interface IReferenciaTareaIndexacionRepository
{
    /// <summary>Consulta la única relación persistida de la tarea y ruta del servidor.</summary>
    /// <param name="idRuta">Ruta que debe contrastarse con la identidad Workflow.</param>
    /// <param name="idTarea">Tarea positiva.</param>
    /// <param name="aliasWorkflow">Alias autenticado de Workflow.</param>
    /// <param name="cancelacion">Cancelación de lecturas.</param>
    /// <returns>Radicado candidato o rechazo controlado; no concede permisos.</returns>
    Task<string> ConsultarRadicadoTareaAsync(int idRuta, int idTarea, string aliasWorkflow, CancellationToken cancelacion = default);
}

/// <summary>Adapta metadatos de ruta existentes con identificador acreditado y valores parametrizados.</summary>
/// <param name="motor">Motor Dapper compartido.</param>
public sealed class ReferenciaTareaIndexacionRepository(IDapperCrudEngine motor) : IReferenciaTareaIndexacionRepository
{
    private sealed class Ruta { public string Nombre { get; set; } = ""; }
    private sealed class Relacion { public string Radicado { get; set; } = ""; }

    /// <summary>Deriva la relación sin suponer que el ID de tarea es el radicado ni aceptar nombres SQL del cliente.</summary>
    /// <param name="idRuta">Ruta positiva obtenida desde la identidad o contrastada después.</param>
    /// <param name="idTarea">Identificador representable por el contrato Workflow actual.</param>
    /// <param name="aliasWorkflow">Alias del servidor.</param>
    /// <param name="cancelacion">Cancelación antes y después del motor legacy.</param>
    /// <returns>Radicado único que el servicio todavía debe autorizar mediante el recorrido existente.</returns>
    public async Task<string> ConsultarRadicadoTareaAsync(int idRuta, int idTarea, string aliasWorkflow, CancellationToken cancelacion = default)
    {
        cancelacion.ThrowIfCancellationRequested();
        if (idRuta <= 0 || idTarea <= 0 || string.IsNullOrWhiteSpace(aliasWorkflow))
            throw new ArgumentException("Referencia de tarea inválida.");
        var rutas = await motor.GetAllAsync<Ruta>(new QueryOptions { DefaultAlias = aliasWorkflow, TableName = "rutas_workflow",
            Columns = ["Nombre_Ruta AS Nombre"], Filters = new() { ["id_Ruta"] = idRuta }, Limit = 2 });
        cancelacion.ThrowIfCancellationRequested();
        if (!rutas.Success) throw new MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud.StorageProcessingException("SOLICITUD_INDEXACION_RESOLUCION_FALLIDA", rutas.Cause);
        var nombre = rutas.Data?.Count() == 1 ? rutas.Data.Single().Nombre : "";
        if (!Regex.IsMatch(nombre, @"\A[A-Za-z_][A-Za-z0-9_]*\z"))
            throw new MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud.StorageProcessingException("SOLICITUD_INDEXACION_RUTA_INVALIDA");
        var relaciones = await motor.GetAllAsync<Relacion>(new QueryOptions { DefaultAlias = aliasWorkflow,
            TableName = "DAT_ADIC_TAR" + nombre, Columns = ["RADICADO AS Radicado"],
            Filters = new() { ["INICIO_TAREAS_WORKFLOW_ID_TAREA"] = idTarea }, Limit = 2 });
        cancelacion.ThrowIfCancellationRequested();
        if (!relaciones.Success) throw new MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud.StorageProcessingException("SOLICITUD_INDEXACION_RESOLUCION_FALLIDA", relaciones.Cause);
        if (relaciones.Data?.Count() != 1 || string.IsNullOrWhiteSpace(relaciones.Data.Single().Radicado))
            throw new MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud.StorageProcessingException("SOLICITUD_INDEXACION_TAREA_NO_RESUELTA");
        return relaciones.Data.Single().Radicado.Trim();
    }
}
