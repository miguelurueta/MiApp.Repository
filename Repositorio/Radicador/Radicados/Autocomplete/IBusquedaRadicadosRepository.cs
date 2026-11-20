using MiApp.Models.Models.Radicacion.Radicados.Autocomplete;
using MiApp.Repository.Repositorio.DataAccess;
namespace MiApp.Repository.Repositorio.Radicador.Radicados.Autocomplete;

/// <summary>Lectura acotada de sugerencias sobre la fuente documental acreditada.</summary>
public interface IBusquedaRadicadosRepository
{
    /// <summary>Consulta un lote de límite más uno, sin escrituras ni consultas de red por sugerencia.</summary>
    /// <param name="criterios">Selección acreditada y búsqueda literal normalizada.</param>
    /// <param name="aliasDa">Alias autenticado; no procede del request JSON.</param>
    /// <param name="diagnostico">Causa principal y fallos secundarios, sin serializar.</param>
    /// <param name="cancellationToken">Cancelación comprobada antes y después de cada lectura heredada.</param>
    /// <returns>Lote ordenado o motivo interno de rechazo/fallo; cancelación se propaga.</returns>
    Task<ResultadoBusquedaRadicados> ConsultarCoincidenciasRadicadosAsync(CriteriosBusquedaRadicados criterios,
        string aliasDa, DatabaseOperationDiagnostics diagnostico, CancellationToken cancellationToken);
}
