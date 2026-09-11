using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.InstrumentosArchivisticos;

public interface IInstrumentoArchivisticoRepository
{
    Task<IReadOnlyList<InstrumentoArchivisticoRow>> ListAsync(int? idOrganigrama, bool soloActivos, string defaultAlias);
    Task<InstrumentoArchivisticoRow?> GetByIdAsync(int idInstrumento, string defaultAlias);
    Task<int?> GetActiveOrganigramaAsync(string defaultAlias);
}

public sealed class InstrumentoArchivisticoRow
{
    public int IdInstrumento { get; init; }
    public string? NombreInstrumento { get; init; }
    public int IdTipoInstrumento { get; init; }
    public int? IdOrganigrama { get; init; }
    public int EstadoInstrumento { get; init; }
    public string? Descripcion { get; init; }
}
