namespace MiApp.Repository.Repositorio.GestorDocumental.InstrumentosArchivisticos;

public interface IInstrumentoArchivisticoRetencionRepository
{
    Task<InstrumentoRetencionInstrumentRow?> GetInstrumentAsync(int idInstrumento, string defaultAlias);
    Task<InstrumentoRetencionConfigurationRow?> GetSeriesRetentionAsync(
        int idInstrumento,
        int idSerie,
        string defaultAlias);
    Task<InstrumentoRetencionConfigurationRow?> GetSubSeriesRetentionAsync(
        int idSerie,
        int idSubSerie,
        string defaultAlias);
}

public sealed class InstrumentoRetencionInstrumentRow
{
    public int IdInstrumento { get; init; }
    public int IdTipoInstrumento { get; init; }
    public int EstadoInstrumento { get; init; }
}

public sealed class InstrumentoRetencionConfigurationRow
{
    public int IdSerie { get; init; }
    public int? IdSubSerie { get; init; }
    public int TiempoRetencionGestion { get; init; }
    public int TiempoRetencionCentral { get; init; }
}
