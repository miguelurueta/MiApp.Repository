using System.Collections;
using System.Data;
using MiApp.DTOs.DTOs.GestorDocumental.Expedientes;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.GestorDocumental.Expedientes;
using MiApp.Repository.Repositorio.GestorDocumental.InstrumentosArchivisticos;
using Xunit;

namespace MiApp.Repository.Tests;

public sealed class ExpedienteQueryContractTests
{
    [Fact]
    public async Task RestrictedScope_IntersectsPrimaryAndPermittedWithActiveOrganizationAreas()
    {
        var engine = new StubEngine((type, options) => options.TableName switch
        {
            "remit_dest_interno" => new[] { new UserAreaRow { IdArea = 9 } },
            "ra_area_departamento_permitida_usuario_gestion" => new[]
                { new UserAreaRow { IdArea = 20 }, new UserAreaRow { IdArea = 99 } },
            "areas_depart_radicacion" => new[]
                { new UserAreaRow { IdArea = 9 }, new UserAreaRow { IdArea = 20 } },
            _ => Array.Empty<UserAreaRow>()
        });

        var result = await new InstrumentoArchivisticoRepository(engine)
            .GetAuthorizedAreaIdsAsync(77, 4, "DA");

        Assert.Equal([9, 20], result);
        var areasQuery = Assert.Single(engine.Queries.Where(x => x.TableName == "areas_depart_radicacion"));
        Assert.Equal(4, areasQuery.Filters["Registro_Organigrama_Id_Organigrama"]);
        Assert.Equal(1, areasQuery.Filters["Estado_Area"]);
        Assert.Equal(1, areasQuery.Filters["Estado_Publico_Area"]);
    }

    [Fact]
    public async Task ClassificationQueries_UseCompleteTuplesAndVisibility()
    {
        var engine = new StubEngine((_, _) => null);
        var repository = new InstrumentoArchivisticoRepository(engine);

        await repository.ListForCreationAsync(4, 9, "DA");
        await repository.ListSeriesAsync(7, 9, [9, 20], "DA");
        await repository.GetSeriesAsync(7, 30, [9], "DA");
        await repository.ListSubSeriesAsync(7, 30, "DA");

        var instrument = engine.Queries[0];
        Assert.Contains(instrument.RawConditions, value => value.Contains("i.Estado_instrumento = 1"));
        Assert.Contains(instrument.RawConditions, value => value.Contains("s.Estado_Publico_Serie = 1"));
        Assert.Equal(4, instrument.RawParameters["IdOrganigrama"]);
        Assert.Equal(9, instrument.RawParameters["IdArea"]);
        var series = engine.Queries[1];
        Assert.Equal(7, series.Filters["Ra_registro_instrumento_archivistico_id_instrumento"]);
        Assert.Equal(9, series.Filters["Areas_Depart_Radicacion_Codigo_Area"]);
        Assert.Equal(1, series.Filters["Estado_Publico_Serie"]);
        var selectedSeries = engine.Queries[2];
        Assert.Equal(30, selectedSeries.Filters["Id_Series"]);
        Assert.Equal(1, selectedSeries.Filters["Estado_Publico_Serie"]);
        var subseries = engine.Queries[3];
        Assert.Equal(7, subseries.Filters["Ra_registro_instrumento_archivistico_id_instrumento"]);
        Assert.Equal(30, subseries.Filters["Series_Documentales_Id_Series"]);
        Assert.Equal(1, subseries.Filters["Estado_SubSerie"]);
        Assert.Equal(1, subseries.Filters["Estado_Publico_Sub_Serie"]);
    }

    [Fact]
    public async Task Autocomplete_UsesFixedColumnEscapedPrefixScopeAndLimitPlusOne()
    {
        var engine = new StubEngine((_, _) => null);
        var repository = new ExpedienteRepository(engine);

        var result = await repository.AutocompleteAsync(
            ExpedienteAutocompleteCampo.AliasExpediente, @"A%_\", 20, [9, 20], "DA");

        Assert.Empty(result.Items);
        var query = Assert.Single(engine.Queries);
        Assert.Contains("TRIM(ALEAS_EXPEDIENTE)", query.RawSelect);
        Assert.Equal(@"A\%\_\\%", query.RawParameters["SearchText"]);
        Assert.Equal(new[] { 9, 20 }, query.RawParameters["AuthorizedAreaIds"]);
        Assert.Equal(21, query.Limit);
        Assert.Contains("AND CODIGO_AREA_TRD IN @AuthorizedAreaIds", query.RawConditions);
    }

    private sealed class StubEngine(Func<Type, QueryOptions, object?> rows) : IDapperCrudEngine
    {
        public List<QueryOptions> Queries { get; } = [];

        public Task<QueryResult<T>> GetAllAsync<T>(QueryOptions option) where T : class
        {
            Queries.Add(option);
            var provided = rows(typeof(T), option);
            var data = provided is IEnumerable values
                ? values.Cast<object>().Where(typeof(T).IsInstanceOfType).Cast<T>()
                : [];
            return Task.FromResult(new QueryResult<T> { Success = true, Data = data });
        }

        public Task<QueryResult<int>> InsertBeginTrandAsync<T>(QueryOptions o, T e, string u, IDbConnection c, IDbTransaction t, bool r = true, string k = "") => throw new NotSupportedException();
        public Task<QueryResult<T>> GetAllBeginTransAsync<T>(QueryOptions o, IDbConnection c, IDbTransaction t, bool f) => throw new NotSupportedException();
        public Task<QueryResult<bool>> UpdateBeginTransAsync(QueryOptions o, IDbConnection c, IDbTransaction t, string u) => throw new NotSupportedException();
        public Task<QueryResult<int>> InsertAsync<T>(QueryOptions o, T e, string u, bool r = true) => throw new NotSupportedException();
        public Task<QueryResult<int>> InsertDynamicWithValidationAsync(QueryOptions o, string u, bool r = false, string k = "") => throw new NotSupportedException();
        public Task<QueryResult<bool>> UpdateAsync<T>(QueryOptions o, T e, string u) => throw new NotSupportedException();
        public Task<QueryResult<bool>> UpdateDynamicWithValidationAsync(QueryOptions o, string u) => throw new NotSupportedException();
        public Task<QueryResult<bool>> DeleteBeginTransAsync<T>(QueryOptions o, IDbConnection c, IDbTransaction t) => throw new NotSupportedException();
        public Task<QueryResult<bool>> DeleteAsync<T>(QueryOptions o) => throw new NotSupportedException();
        public QueryOptions CreateQuery() => new();
    }
}
