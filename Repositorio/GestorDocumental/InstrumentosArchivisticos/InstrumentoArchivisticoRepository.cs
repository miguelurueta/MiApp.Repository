using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.InstrumentosArchivisticos;

public sealed class InstrumentoArchivisticoRepository : IInstrumentoArchivisticoRepository
{
    private readonly IDapperCrudEngine _engine;
    public InstrumentoArchivisticoRepository(IDapperCrudEngine engine) => _engine = engine;

    public async Task<IReadOnlyList<InstrumentoArchivisticoRow>> ListAsync(int? idOrganigrama, bool soloActivos, string defaultAlias)
    {
        var filters = new Dictionary<string, object>();
        if (soloActivos) filters["Estado_instrumento"] = 1;
        if (idOrganigrama.HasValue) filters["registro_organigrama_ID_ORGANIGRAMA"] = idOrganigrama.Value;
        var result = await _engine.GetAllAsync<InstrumentoArchivisticoRow>(new QueryOptions
        {
            TableName = "ra_registro_instrumento_archivistico", DefaultAlias = defaultAlias, Filters = filters,
            Columns = ["id_instrumento AS IdInstrumento", "nombre_instrumento AS NombreInstrumento", "id_tipo_instrumento AS IdTipoInstrumento", "registro_organigrama_ID_ORGANIGRAMA AS IdOrganigrama", "Estado_instrumento AS EstadoInstrumento", "Descripcion AS Descripcion"],
            OrderByFields = [new OrderByField { Column = "id_tipo_instrumento", Direction = "ASC" }, new OrderByField { Column = "id_instrumento", Direction = "ASC" }]
        });
        if (!result.Success) throw new InvalidOperationException("INSTRUMENTO_REPOSITORY_FAILED");
        return result.Data.ToList();
    }

    public async Task<InstrumentoArchivisticoRow?> GetByIdAsync(int idInstrumento, string defaultAlias)
    {
        var result = await _engine.GetAllAsync<InstrumentoArchivisticoRow>(new QueryOptions
        {
            TableName = "ra_registro_instrumento_archivistico", DefaultAlias = defaultAlias, Limit = 1,
            Filters = new Dictionary<string, object> { ["id_instrumento"] = idInstrumento },
            Columns = ["id_instrumento AS IdInstrumento", "nombre_instrumento AS NombreInstrumento", "id_tipo_instrumento AS IdTipoInstrumento", "registro_organigrama_ID_ORGANIGRAMA AS IdOrganigrama", "Estado_instrumento AS EstadoInstrumento", "Descripcion AS Descripcion"]
        });
        if (!result.Success) throw new InvalidOperationException("INSTRUMENTO_REPOSITORY_FAILED");
        return result.Data.FirstOrDefault();
    }

    public async Task<int?> GetActiveOrganigramaAsync(string defaultAlias)
    {
        var result = await _engine.GetAllAsync<ActiveOrganigramaRow>(new QueryOptions
        {
            TableName = "registro_organigrama", DefaultAlias = defaultAlias, Limit = 1,
            Filters = new Dictionary<string, object> { ["ESTADO_ORGANIGRAMA"] = 1 },
            Columns = ["ID_ORGANIGRAMA AS IdOrganigrama"],
            OrderByFields = [new OrderByField { Column = "ID_ORGANIGRAMA", Direction = "ASC" }]
        });
        if (!result.Success) throw new InvalidOperationException("INSTRUMENTO_SCOPE_FAILED");
        return result.Data.FirstOrDefault()?.IdOrganigrama;
    }
}

internal sealed class ActiveOrganigramaRow { public int IdOrganigrama { get; init; } }
