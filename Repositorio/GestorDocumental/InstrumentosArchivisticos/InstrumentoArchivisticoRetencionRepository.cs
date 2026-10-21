using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.InstrumentosArchivisticos;

public sealed class InstrumentoArchivisticoRetencionRepository : IInstrumentoArchivisticoRetencionRepository
{
    private readonly IDapperCrudEngine _engine;

    public InstrumentoArchivisticoRetencionRepository(IDapperCrudEngine engine) => _engine = engine;

    public async Task<InstrumentoRetencionInstrumentRow?> GetInstrumentAsync(
        int idInstrumento,
        string defaultAlias)
    {
        var result = await _engine.GetAllAsync<InstrumentoRetencionInstrumentRow>(new QueryOptions
        {
            TableName = "ra_registro_instrumento_archivistico",
            DefaultAlias = defaultAlias,
            Limit = 1,
            Filters = new Dictionary<string, object> { ["id_instrumento"] = idInstrumento },
            Columns =
            [
                "id_instrumento AS IdInstrumento",
                "id_tipo_instrumento AS IdTipoInstrumento",
                "Estado_instrumento AS EstadoInstrumento"
            ]
        });

        EnsureSuccess(result);
        return result.Data.FirstOrDefault();
    }

    public async Task<InstrumentoRetencionConfigurationRow?> GetSeriesRetentionAsync(
        int idInstrumento,
        int idSerie,
        string defaultAlias)
    {
        var result = await _engine.GetAllAsync<InstrumentoRetencionConfigurationRow>(new QueryOptions
        {
            TableName = "series_documentales",
            DefaultAlias = defaultAlias,
            Limit = 1,
            Filters = new Dictionary<string, object>
            {
                ["Id_Series"] = idSerie,
                ["Ra_registro_instrumento_archivistico_id_instrumento"] = idInstrumento
            },
            Columns =
            [
                "Id_Series AS IdSerie",
                "Tiempo_Ret_Arch_Gestion AS TiempoRetencionGestion",
                "Tiempo_Ret_Arch_Central AS TiempoRetencionCentral"
            ]
        });

        EnsureSuccess(result);
        return result.Data.FirstOrDefault();
    }

    public async Task<InstrumentoRetencionConfigurationRow?> GetSubSeriesRetentionAsync(
        int idSerie,
        int idSubSerie,
        string defaultAlias)
    {
        var result = await _engine.GetAllAsync<InstrumentoRetencionConfigurationRow>(new QueryOptions
        {
            TableName = "subseries_documentales",
            DefaultAlias = defaultAlias,
            Limit = 1,
            Filters = new Dictionary<string, object>
            {
                ["Id_SubSeries"] = idSubSerie,
                ["Series_Documentales_Id_Series"] = idSerie
            },
            Columns =
            [
                "Series_Documentales_Id_Series AS IdSerie",
                "Id_SubSeries AS IdSubSerie",
                "TIEMPO_RET_ARCH_GESTION AS TiempoRetencionGestion",
                "TIEMPO_RET_ARCH_CENTRAL AS TiempoRetencionCentral"
            ]
        });

        EnsureSuccess(result);
        return result.Data.FirstOrDefault();
    }

    private static void EnsureSuccess<T>(QueryResult<T> result)
    {
        if (!result.Success)
            throw new InvalidOperationException("INSTRUMENTO_RETENCION_REPOSITORY_FAILED", result.Cause ??
                (string.IsNullOrWhiteSpace(result.ErrorMessage) ? null : new InvalidOperationException(result.ErrorMessage)));
    }
}
