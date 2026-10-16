using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.InstrumentosArchivisticos;

public interface IInstrumentoArchivisticoRepository
{
    Task<IReadOnlyList<InstrumentoArchivisticoRow>> ListAsync(int? idOrganigrama, bool soloActivos, string defaultAlias);
    Task<IReadOnlyList<InstrumentoArchivisticoRow>> ListForCreationAsync(int idOrganigrama, int idArea, string defaultAlias);
    Task<InstrumentoArchivisticoRow?> GetByIdAsync(int idInstrumento, string defaultAlias);
    Task<IReadOnlyList<int>> ListActiveOrganigramaIdsAsync(string defaultAlias);
    Task<UserPrimaryAreaRow?> GetUserPrimaryAreaAsync(int idUsuario, string defaultAlias);
    Task<IReadOnlyList<int>> GetAuthorizedAreaIdsAsync(int idUsuario, int idOrganigrama, string defaultAlias);
    Task<IReadOnlyList<InstrumentoArchivisticoSerieRow>> ListSeriesAsync(int idInstrumento, IReadOnlyCollection<int>? authorizedAreaIds, string defaultAlias);
    Task<IReadOnlyList<InstrumentoArchivisticoSerieRow>> ListSeriesAsync(int idInstrumento, int idArea, IReadOnlyCollection<int>? authorizedAreaIds, string defaultAlias);
    Task<InstrumentoArchivisticoSerieRow?> GetSeriesAsync(int idInstrumento, int idSerie, IReadOnlyCollection<int>? authorizedAreaIds, string defaultAlias);
    Task<IReadOnlyList<InstrumentoArchivisticoSubSerieRow>> ListSubSeriesAsync(int idInstrumento, int idSerie, string defaultAlias);
}

public sealed class InstrumentoArchivisticoSubSerieRow
{
    public int IdSubSerie { get; init; }
    public int ConsecutivoSubSerie { get; init; }
    public string? CodigoArbitrario { get; init; }
    public string? NombreSubSerie { get; init; }
    public int IdSerie { get; init; }
    public int IdInstrumento { get; init; }
    public int EstadoSubSerie { get; init; }
    public int EstadoPublicoSubSerie { get; init; }
}

public sealed class InstrumentoArchivisticoSerieRow
{
    public int IdSerie { get; init; }
    public int ConsecutivoSerie { get; init; }
    public string? NombreSerie { get; init; }
    public int IdInstrumento { get; init; }
    public int? IdArea { get; init; }
    public int EstadoPublicoSerie { get; init; }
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

public sealed class UserPrimaryAreaRow
{
    public int IdArea { get; init; }
    public int IdOrganigrama { get; init; }
    public int EstadoArea { get; init; }
    public int EstadoPublicoArea { get; init; }
}
