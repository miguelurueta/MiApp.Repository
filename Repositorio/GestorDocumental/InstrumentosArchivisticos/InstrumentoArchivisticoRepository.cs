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

    public async Task<IReadOnlyList<InstrumentoArchivisticoRow>> ListForCreationAsync(
        int idOrganigrama, int idArea, string defaultAlias)
    {
        var result = await _engine.GetAllAsync<InstrumentoArchivisticoRow>(new QueryOptions
        {
            TableName = "ra_registro_instrumento_archivistico AS i",
            DefaultAlias = defaultAlias,
            RawSelect = "DISTINCT i.id_instrumento AS IdInstrumento, i.nombre_instrumento AS NombreInstrumento, i.id_tipo_instrumento AS IdTipoInstrumento, i.registro_organigrama_ID_ORGANIGRAMA AS IdOrganigrama, i.Estado_instrumento AS EstadoInstrumento, i.Descripcion AS Descripcion",
            Joins =
            [
                "INNER JOIN series_documentales AS s ON s.Ra_registro_instrumento_archivistico_id_instrumento = i.id_instrumento",
                "INNER JOIN areas_depart_radicacion AS a ON a.Codigo_Area = s.Areas_Depart_Radicacion_Codigo_Area AND a.Registro_Organigrama_Id_Organigrama = i.registro_organigrama_ID_ORGANIGRAMA"
            ],
            RawConditions =
            [
                "WHERE i.Estado_instrumento = 1",
                "AND i.registro_organigrama_ID_ORGANIGRAMA = @IdOrganigrama",
                "AND s.Areas_Depart_Radicacion_Codigo_Area = @IdArea",
                "AND s.Estado_Publico_Serie = 1",
                "AND a.Estado_Area = 1",
                "AND a.Estado_Publico_Area = 1"
            ],
            RawParameters = new Dictionary<string, object>
            {
                ["IdOrganigrama"] = idOrganigrama,
                ["IdArea"] = idArea
            },
            OrderByFields =
            [
                new OrderByField { Column = "i.id_tipo_instrumento", Direction = "ASC" },
                new OrderByField { Column = "i.id_instrumento", Direction = "ASC" }
            ]
        });
        if (!result.Success) throw new InvalidOperationException("INSTRUMENTO_REPOSITORY_FAILED");
        return result.Data.ToList();
    }

    public async Task<IReadOnlyList<int>> ListActiveOrganigramaIdsAsync(string defaultAlias)
    {
        var result = await _engine.GetAllAsync<ActiveOrganigramaRow>(new QueryOptions
        {
            TableName = "registro_organigrama", DefaultAlias = defaultAlias,
            Filters = new Dictionary<string, object> { ["ESTADO_ORGANIGRAMA"] = 1 },
            Columns = ["ID_ORGANIGRAMA AS IdOrganigrama"],
            OrderByFields = [new OrderByField { Column = "ID_ORGANIGRAMA", Direction = "ASC" }]
        });
        if (!result.Success) throw new InvalidOperationException("INSTRUMENTO_SCOPE_FAILED");
        return result.Data.Select(x => x.IdOrganigrama).Where(x => x > 0).Distinct().ToList();
    }

    public async Task<UserPrimaryAreaRow?> GetUserPrimaryAreaAsync(int idUsuario, string defaultAlias)
    {
        var userResult = await _engine.GetAllAsync<UserAreaRow>(new QueryOptions
        {
            TableName = "remit_dest_interno", DefaultAlias = defaultAlias, Limit = 1,
            Filters = new Dictionary<string, object> { ["id_Remit_Dest_Int"] = idUsuario },
            Columns = ["Areas_Dep_Radicacion_id_Areas_Dep AS IdArea"]
        });
        if (!userResult.Success) throw new InvalidOperationException("INSTRUMENTO_SCOPE_FAILED");
        var idArea = userResult.Data.Select(x => x.IdArea).FirstOrDefault(x => x > 0);
        if (idArea <= 0) return null;

        var areaResult = await _engine.GetAllAsync<UserPrimaryAreaRow>(new QueryOptions
        {
            TableName = "areas_depart_radicacion", DefaultAlias = defaultAlias, Limit = 1,
            Filters = new Dictionary<string, object> { ["Codigo_Area"] = idArea },
            Columns =
            [
                "Codigo_Area AS IdArea",
                "Registro_Organigrama_Id_Organigrama AS IdOrganigrama",
                "Estado_Area AS EstadoArea",
                "Estado_Publico_Area AS EstadoPublicoArea"
            ]
        });
        if (!areaResult.Success) throw new InvalidOperationException("INSTRUMENTO_SCOPE_FAILED");
        return areaResult.Data.FirstOrDefault();
    }

    public async Task<IReadOnlyList<int>> GetAuthorizedAreaIdsAsync(int idUsuario, int idOrganigrama, string defaultAlias)
    {
        var userResult = await _engine.GetAllAsync<UserAreaRow>(new QueryOptions
        {
            TableName = "remit_dest_interno", DefaultAlias = defaultAlias, Limit = 1,
            Filters = new Dictionary<string, object> { ["id_Remit_Dest_Int"] = idUsuario },
            Columns = ["Areas_Dep_Radicacion_id_Areas_Dep AS IdArea"]
        });
        var permittedResult = await _engine.GetAllAsync<UserAreaRow>(new QueryOptions
        {
            TableName = "ra_area_departamento_permitida_usuario_gestion", DefaultAlias = defaultAlias,
            Filters = new Dictionary<string, object> { ["remit_dest_interno_id_Remit_Dest_Int"] = idUsuario },
            Columns = ["AREA_ARCHIVO_ID_AREA AS IdArea"]
        });
        var organigramaAreasResult = await _engine.GetAllAsync<UserAreaRow>(new QueryOptions
        {
            TableName = "areas_depart_radicacion", DefaultAlias = defaultAlias,
            Filters = new Dictionary<string, object>
            {
                ["Registro_Organigrama_Id_Organigrama"] = idOrganigrama,
                ["Estado_Area"] = 1,
                ["Estado_Publico_Area"] = 1
            },
            Columns = ["Codigo_Area AS IdArea"]
        });
        if (!userResult.Success || !permittedResult.Success || !organigramaAreasResult.Success)
            throw new InvalidOperationException("INSTRUMENTO_SCOPE_FAILED");

        var organigramaAreas = organigramaAreasResult.Data.Select(x => x.IdArea).Where(x => x > 0).ToHashSet();
        return userResult.Data.Concat(permittedResult.Data).Select(x => x.IdArea)
            .Where(x => x > 0 && organigramaAreas.Contains(x)).Distinct().Order().ToList();
    }

    public async Task<IReadOnlyList<InstrumentoArchivisticoSerieRow>> ListSeriesAsync(
        int idInstrumento, IReadOnlyCollection<int>? authorizedAreaIds, string defaultAlias)
    {
        if (authorizedAreaIds is { Count: 0 }) return [];
        var options = new QueryOptions
        {
            TableName = "series_documentales", DefaultAlias = defaultAlias,
            Filters = new Dictionary<string, object>
            {
                ["Ra_registro_instrumento_archivistico_id_instrumento"] = idInstrumento,
                ["Estado_Publico_Serie"] = 1
            },
            Columns = ["Id_Series AS IdSerie", "Consecutivo_serie AS ConsecutivoSerie", "NOMBRE_SERIE AS NombreSerie", "Ra_registro_instrumento_archivistico_id_instrumento AS IdInstrumento", "Areas_Depart_Radicacion_Codigo_Area AS IdArea", "Estado_Publico_Serie AS EstadoPublicoSerie"],
            OrderByFields = [new OrderByField { Column = "Areas_Depart_Radicacion_Codigo_Area", Direction = "ASC" }, new OrderByField { Column = "Consecutivo_serie", Direction = "ASC" }]
        };
        if (authorizedAreaIds is not null)
        {
            options.RawConditions = ["AND Areas_Depart_Radicacion_Codigo_Area IN @AuthorizedAreaIds"];
            options.RawParameters = new Dictionary<string, object> { ["AuthorizedAreaIds"] = authorizedAreaIds.ToArray() };
        }
        var result = await _engine.GetAllAsync<InstrumentoArchivisticoSerieRow>(options);
        if (!result.Success) throw new InvalidOperationException("INSTRUMENTO_SERIES_REPOSITORY_FAILED");
        return result.Data.ToList();
    }

    public async Task<IReadOnlyList<InstrumentoArchivisticoSerieRow>> ListSeriesAsync(
        int idInstrumento, int idArea, IReadOnlyCollection<int>? authorizedAreaIds, string defaultAlias)
    {
        if (authorizedAreaIds is not null && !authorizedAreaIds.Contains(idArea)) return [];
        var result = await _engine.GetAllAsync<InstrumentoArchivisticoSerieRow>(new QueryOptions
        {
            TableName = "series_documentales", DefaultAlias = defaultAlias,
            Filters = new Dictionary<string, object>
            {
                ["Ra_registro_instrumento_archivistico_id_instrumento"] = idInstrumento,
                ["Areas_Depart_Radicacion_Codigo_Area"] = idArea,
                ["Estado_Publico_Serie"] = 1
            },
            Columns = ["Id_Series AS IdSerie", "Consecutivo_serie AS ConsecutivoSerie", "NOMBRE_SERIE AS NombreSerie", "Ra_registro_instrumento_archivistico_id_instrumento AS IdInstrumento", "Areas_Depart_Radicacion_Codigo_Area AS IdArea", "Estado_Publico_Serie AS EstadoPublicoSerie"],
            OrderByFields = [new OrderByField { Column = "Consecutivo_serie", Direction = "ASC" }, new OrderByField { Column = "Id_Series", Direction = "ASC" }]
        });
        if (!result.Success) throw new InvalidOperationException("INSTRUMENTO_SERIES_REPOSITORY_FAILED");
        return result.Data.ToList();
    }

    public async Task<InstrumentoArchivisticoSerieRow?> GetSeriesAsync(
        int idInstrumento, int idSerie, IReadOnlyCollection<int>? authorizedAreaIds, string defaultAlias)
    {
        if (authorizedAreaIds is { Count: 0 }) return null;
        var options = new QueryOptions
        {
            TableName = "series_documentales", DefaultAlias = defaultAlias, Limit = 1,
            Filters = new Dictionary<string, object>
            {
                ["Id_Series"] = idSerie,
                ["Ra_registro_instrumento_archivistico_id_instrumento"] = idInstrumento,
                ["Estado_Publico_Serie"] = 1
            },
            Columns = ["Id_Series AS IdSerie", "Consecutivo_serie AS ConsecutivoSerie", "NOMBRE_SERIE AS NombreSerie", "Ra_registro_instrumento_archivistico_id_instrumento AS IdInstrumento", "Areas_Depart_Radicacion_Codigo_Area AS IdArea", "Estado_Publico_Serie AS EstadoPublicoSerie"]
        };
        if (authorizedAreaIds is not null)
        {
            options.RawConditions = ["AND Areas_Depart_Radicacion_Codigo_Area IN @AuthorizedAreaIds"];
            options.RawParameters = new Dictionary<string, object> { ["AuthorizedAreaIds"] = authorizedAreaIds.ToArray() };
        }
        var result = await _engine.GetAllAsync<InstrumentoArchivisticoSerieRow>(options);
        if (!result.Success) throw new InvalidOperationException("INSTRUMENTO_SERIES_REPOSITORY_FAILED");
        return result.Data.FirstOrDefault();
    }

    public async Task<IReadOnlyList<InstrumentoArchivisticoSubSerieRow>> ListSubSeriesAsync(
        int idInstrumento, int idSerie, string defaultAlias)
    {
        var result = await _engine.GetAllAsync<InstrumentoArchivisticoSubSerieRow>(new QueryOptions
        {
            TableName = "subseries_documentales", DefaultAlias = defaultAlias,
            Filters = new Dictionary<string, object>
            {
                ["Series_Documentales_Id_Series"] = idSerie,
                ["Ra_registro_instrumento_archivistico_id_instrumento"] = idInstrumento,
                ["Estado_SubSerie"] = 1,
                ["Estado_Publico_Sub_Serie"] = 1
            },
            Columns = ["Id_SubSeries AS IdSubSerie", "Consecutivo_Subserie AS ConsecutivoSubSerie", "Codigo_Arbitrario AS CodigoArbitrario", "Nombre_Subserie AS NombreSubSerie", "Series_Documentales_Id_Series AS IdSerie", "Ra_registro_instrumento_archivistico_id_instrumento AS IdInstrumento", "Estado_SubSerie AS EstadoSubSerie", "Estado_Publico_Sub_Serie AS EstadoPublicoSubSerie"],
            OrderByFields = [new OrderByField { Column = "Nombre_Subserie", Direction = "ASC" }, new OrderByField { Column = "Id_SubSeries", Direction = "ASC" }]
        });
        if (!result.Success) throw new InvalidOperationException("INSTRUMENTO_SUBSERIES_REPOSITORY_FAILED");
        return result.Data.ToList();
    }
}

internal sealed class ActiveOrganigramaRow { public int IdOrganigrama { get; init; } }
public sealed class UserAreaRow { public int IdArea { get; init; } }
