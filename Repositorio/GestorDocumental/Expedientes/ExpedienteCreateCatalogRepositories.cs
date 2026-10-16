using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Expedientes;

public interface IExpedienteTypeCatalogRepository
{
    Task<IReadOnlyList<ExpedienteTypeRow>> ListActiveAsync(string defaultAlias);
}

public interface IArchivoCatalogRepository
{
    Task<IReadOnlyList<DocumentUnitTypeRow>> ListDocumentUnitTypesAsync(string defaultAlias);
    Task<IReadOnlyList<ConservationUnitTypeRow>> ListConservationUnitTypesAsync(string defaultAlias);
    Task<IReadOnlyList<FondoRow>> ListFondosAsync(string defaultAlias);
    Task<IReadOnlyList<ArchiveCycleRow>> ListCyclesAsync(string defaultAlias);
}

public interface IOrganizationalStructureCatalogRepository
{
    Task<IReadOnlyList<OrganigramaRow>> ListActiveOrganigramasAsync(string defaultAlias);
    Task<IReadOnlyList<OrganizationalAreaRow>> ListActiveAreasAsync(int organigramaId, IReadOnlyCollection<int>? authorizedAreaIds, string defaultAlias);
}

public sealed class ExpedienteTypeCatalogRepository(IDapperCrudEngine engine) : IExpedienteTypeCatalogRepository
{
    public async Task<IReadOnlyList<ExpedienteTypeRow>> ListActiveAsync(string defaultAlias)
    {
        var result = await engine.GetAllAsync<ExpedienteTypeRow>(new QueryOptions
        {
            TableName = "ra_tipo_expediente", DefaultAlias = defaultAlias,
            Filters = new Dictionary<string, object> { ["ESTADO_TIPO"] = 1 },
            Columns = ["ID_TIPO_EXPEDIENTE AS Id", "NOMBRE_TIPO_EXPEDIENTE AS Name", "ESTADO_TIPO AS State", "REQUIERE_UNIDAD_CONSERVACION AS RequiresConservationUnit"],
            OrderByFields = [new OrderByField { Column = "NOMBRE_TIPO_EXPEDIENTE", Direction = "ASC" }]
        });
        return Ensure(result, "EXPEDIENTE_TYPE_CATALOG_FAILED");
    }

    private static IReadOnlyList<T> Ensure<T>(QueryResult<T> result, string code) =>
        result.Success ? result.Data.ToList() : throw new InvalidOperationException(code);
}

public sealed class ArchivoCatalogRepository(IDapperCrudEngine engine) : IArchivoCatalogRepository
{
    public async Task<IReadOnlyList<DocumentUnitTypeRow>> ListDocumentUnitTypesAsync(string alias) => Ensure(
        await engine.GetAllAsync<DocumentUnitTypeRow>(Options("tipos_unidad_documental", alias,
            ["ID_TIPO_UNIDAD_DOCUMENTAL AS Id", "NOMBRE_TIPO_UNIDAD_DOCUMENTAL AS Name"], "NOMBRE_TIPO_UNIDAD_DOCUMENTAL")),
        "DOCUMENT_UNIT_TYPE_CATALOG_FAILED");

    public async Task<IReadOnlyList<ConservationUnitTypeRow>> ListConservationUnitTypesAsync(string alias) => Ensure(
        await engine.GetAllAsync<ConservationUnitTypeRow>(Options("tipo_unidad_conservacion", alias,
            ["ID_TIPO_UNIDAD AS Id", "NOMBRE_TIPO_UNIDAD AS Name", "DESCRIPCION_UNIDAD AS Description", "ACTIVO_PARA_EXPEDIENTE AS ActiveForExpediente"],
            "NOMBRE_TIPO_UNIDAD", new() { ["ACTIVO_PARA_EXPEDIENTE"] = 1 })), "CONSERVATION_UNIT_TYPE_CATALOG_FAILED");

    public async Task<IReadOnlyList<FondoRow>> ListFondosAsync(string alias) => Ensure(
        await engine.GetAllAsync<FondoRow>(Options("ra_de_fondo_documental", alias,
            ["Id_fondo_documental AS Id", "Nombre_fondo_documental AS Name", "estado_ciclo_archivo AS State"],
            "Nombre_fondo_documental", new() { ["estado_ciclo_archivo"] = 1 })), "FONDO_CATALOG_FAILED");

    public async Task<IReadOnlyList<ArchiveCycleRow>> ListCyclesAsync(string alias) => Ensure(
        await engine.GetAllAsync<ArchiveCycleRow>(Options("ra_de_tipos_ciclos_archivo", alias,
            ["Id_tipos_ciclo_archivo AS Id", "Nombre_Tipo_ciclo_archivo AS Name", "estado_ciclo_archivo AS State"],
            "Nombre_Tipo_ciclo_archivo", new() { ["estado_ciclo_archivo"] = 1 })), "ARCHIVE_CYCLE_CATALOG_FAILED");

    private static QueryOptions Options(string table, string alias, List<string> columns, string order, Dictionary<string, object>? filters = null) => new()
    {
        TableName = table, DefaultAlias = alias, Columns = columns, Filters = filters ?? [],
        OrderByFields = [new OrderByField { Column = order, Direction = "ASC" }]
    };
    private static IReadOnlyList<T> Ensure<T>(QueryResult<T> result, string code) =>
        result.Success ? result.Data.ToList() : throw new InvalidOperationException(code);
}

public sealed class OrganizationalStructureCatalogRepository(IDapperCrudEngine engine) : IOrganizationalStructureCatalogRepository
{
    public async Task<IReadOnlyList<OrganigramaRow>> ListActiveOrganigramasAsync(string alias)
    {
        var result = await engine.GetAllAsync<OrganigramaRow>(new QueryOptions
        {
            TableName = "registro_organigrama", DefaultAlias = alias,
            Filters = new Dictionary<string, object> { ["ESTADO_ORGANIGRAMA"] = 1 },
            Columns = ["ID_ORGANIGRAMA AS Id", "NOMBRE_ORGANIGRAMA AS Name", "ESTADO_ORGANIGRAMA AS State"],
            OrderByFields = [new OrderByField { Column = "ID_ORGANIGRAMA", Direction = "ASC" }]
        });
        return Ensure(result, "ORGANIGRAMA_CATALOG_FAILED");
    }

    public async Task<IReadOnlyList<OrganizationalAreaRow>> ListActiveAreasAsync(int organigramaId, IReadOnlyCollection<int>? authorizedAreaIds, string alias)
    {
        if (authorizedAreaIds is { Count: 0 }) return [];
        var options = new QueryOptions
        {
            TableName = "areas_depart_radicacion", DefaultAlias = alias,
            Filters = new Dictionary<string, object>
            {
                ["Registro_Organigrama_Id_Organigrama"] = organigramaId,
                ["Estado_Area"] = 1,
                ["Estado_Publico_Area"] = 1
            },
            Columns = ["Codigo_Area AS Id", "Registro_Organigrama_Id_Organigrama AS OrganigramaId", "Codigo_Arbitrario AS Code", "Nombre_Area AS Name", "Estado_Area AS State"],
            OrderByFields = [new OrderByField { Column = "Nombre_Area", Direction = "ASC" }]
        };
        if (authorizedAreaIds is not null)
        {
            options.RawConditions = ["AND Codigo_Area IN @AuthorizedAreaIds"];
            options.RawParameters = new Dictionary<string, object> { ["AuthorizedAreaIds"] = authorizedAreaIds.ToArray() };
        }
        return Ensure(await engine.GetAllAsync<OrganizationalAreaRow>(options), "AREA_CATALOG_FAILED");
    }

    private static IReadOnlyList<T> Ensure<T>(QueryResult<T> result, string code) =>
        result.Success ? result.Data.ToList() : throw new InvalidOperationException(code);
}

public sealed class ExpedienteTypeRow { public int Id { get; init; } public string? Name { get; init; } public int State { get; init; } public int RequiresConservationUnit { get; init; } }
public sealed class DocumentUnitTypeRow { public int Id { get; init; } public string? Name { get; init; } }
public sealed class ConservationUnitTypeRow { public int Id { get; init; } public string? Name { get; init; } public string? Description { get; init; } public int ActiveForExpediente { get; init; } }
public sealed class FondoRow { public int Id { get; init; } public string? Name { get; init; } public int State { get; init; } }
public sealed class ArchiveCycleRow { public int Id { get; init; } public string? Name { get; init; } public int State { get; init; } }
public sealed class OrganigramaRow { public int Id { get; init; } public string? Name { get; init; } public int State { get; init; } }
public sealed class OrganizationalAreaRow { public int Id { get; init; } public int OrganigramaId { get; init; } public string? Code { get; init; } public string? Name { get; init; } public int State { get; init; } }
