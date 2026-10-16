using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.InstrumentosArchivisticos;

public sealed class InstrumentoArchivisticoCicloRepository : IInstrumentoArchivisticoCicloRepository
{
    private readonly IDapperCrudEngine _engine;

    public InstrumentoArchivisticoCicloRepository(IDapperCrudEngine engine) => _engine = engine;

    public async Task<InstrumentoArchivisticoCicloContextRow?> GetInstrumentAsync(int idInstrumento, string defaultAlias)
    {
        var result = await _engine.GetAllAsync<InstrumentoArchivisticoCicloContextRow>(new QueryOptions
        {
            TableName = "ra_registro_instrumento_archivistico",
            DefaultAlias = defaultAlias,
            Limit = 1,
            Filters = new Dictionary<string, object>
            {
                ["id_instrumento"] = idInstrumento,
                ["Estado_instrumento"] = 1
            },
            Columns =
            [
                "id_instrumento AS IdInstrumento",
                "id_tipo_instrumento AS IdTipoInstrumento",
                "registro_organigrama_ID_ORGANIGRAMA AS IdOrganigrama",
                "Estado_instrumento AS EstadoInstrumento"
            ]
        });

        if (!result.Success) throw new InvalidOperationException("INSTRUMENTO_CICLOS_REPOSITORY_FAILED");
        return result.Data.FirstOrDefault();
    }

    public async Task<IReadOnlyList<InstrumentoArchivisticoCicloRow>> ListCyclesAsync(int idTipoInstrumento, string defaultAlias)
    {
        var result = await _engine.GetAllAsync<InstrumentoArchivisticoCicloRow>(new QueryOptions
        {
            TableName = "ra_de_tipos_ciclos_archivo",
            DefaultAlias = defaultAlias,
            Filters = new Dictionary<string, object> { ["estado_ciclo_archivo"] = idTipoInstrumento },
            Columns =
            [
                "Id_tipos_ciclo_archivo AS IdCiclo",
                "Nombre_Tipo_ciclo_archivo AS NombreCiclo"
            ],
            OrderByFields = [new OrderByField { Column = "Id_tipos_ciclo_archivo", Direction = "ASC" }]
        });

        if (!result.Success) throw new InvalidOperationException("INSTRUMENTO_CICLOS_REPOSITORY_FAILED");
        return result.Data.ToList();
    }
}
