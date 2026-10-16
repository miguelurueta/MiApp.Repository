using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.InstrumentosArchivisticos;

public interface IInstrumentoArchivisticoCicloRepository
{
    Task<InstrumentoArchivisticoCicloContextRow?> GetInstrumentAsync(int idInstrumento, string defaultAlias);
    Task<IReadOnlyList<InstrumentoArchivisticoCicloRow>> ListCyclesAsync(int idTipoInstrumento, string defaultAlias);
}

public sealed class InstrumentoArchivisticoCicloContextRow
{
    public int IdInstrumento { get; init; }
    public int IdTipoInstrumento { get; init; }
    public int? IdOrganigrama { get; init; }
    public int EstadoInstrumento { get; init; }
}

public sealed class InstrumentoArchivisticoCicloRow
{
    public int IdCiclo { get; init; }
    public string? NombreCiclo { get; init; }
}
