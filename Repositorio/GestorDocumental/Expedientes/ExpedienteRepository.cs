using MiApp.DTOs.DTOs.GestorDocumental.Expedientes;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Expedientes;

public interface IExpedienteRepository
{
    Task<IReadOnlyList<ExpedienteSearchResultDto>> SearchAsync(string texto, int limit, int offset, bool soloActivos, bool incluirCerrados, string defaultAlias);
    Task<ExpedienteDetalleDto?> GetByIdAsync(int idExpediente, string defaultAlias);
}

public sealed class ExpedienteRepository : IExpedienteRepository
{
    private readonly IDapperCrudEngine _engine;
    public ExpedienteRepository(IDapperCrudEngine engine) => _engine = engine;

    public async Task<IReadOnlyList<ExpedienteSearchResultDto>> SearchAsync(string texto, int limit, int offset, bool soloActivos, bool incluirCerrados, string defaultAlias)
    {
        var normalized = texto.Trim();
        if (normalized.Length == 0) return [];

        var filters = new Dictionary<string, object>
        {
            ["CODIGO_UNICO"] = normalized,
            ["ALEAS_EXPEDIENTE"] = normalized,
            ["NOMBRE_PERSONA_EXPEDIENTE"] = normalized,
            ["IDENTIFICACION_PERSONA_EXPEDIENTE"] = normalized,
            ["NOMBRE_RESPONSABLE_EXPEDIENTE"] = normalized,
            ["IDENFICACION_RESPONSABLE_EXPEDIENTE"] = normalized
        };
        var options = new QueryOptions
        {
            TableName = "expediente_archivo",
            DefaultAlias = defaultAlias,
            Columns = ["ID_EXPEDIENTE AS IdExpediente", "CODIGO_UNICO AS CodigoUnico", "ALEAS_EXPEDIENTE AS AliasExpediente", "ESTADO_EXPEDIENTE AS EstadoExpediente", "NOMBRE_RESPONSABLE_EXPEDIENTE AS NombreResponsable", "IDENFICACION_RESPONSABLE_EXPEDIENTE AS IdentificacionResponsable"],
            Filters = filters,
            UseLikeOperator = true,
            UseOrOperator = true,
            Limit = Math.Clamp(limit, 1, 50),
            Offset = Math.Max(0, offset),
            OrderByFields = [new OrderByField { Column = "CODIGO_UNICO", Direction = "DESC" }]
        };
        var result = await _engine.GetAllAsync<ExpedienteSearchRow>(options);
        if (!result.Success) throw new InvalidOperationException("EXPEDIENTE_REPOSITORY_FAILED");
        return result.Data.Select(x => new ExpedienteSearchResultDto
        {
            IdExpediente = x.IdExpediente, CodigoUnico = x.CodigoUnico ?? string.Empty,
            AliasExpediente = x.AliasExpediente, EstadoExpediente = x.EstadoExpediente,
            NombreResponsable = x.NombreResponsable, IdentificacionResponsable = x.IdentificacionResponsable,
            Seleccionable = incluirCerrados || !soloActivos || x.EstadoExpediente == 1
        }).Where(x => incluirCerrados || !soloActivos || x.EstadoExpediente == 1).ToList();
    }

    public async Task<ExpedienteDetalleDto?> GetByIdAsync(int idExpediente, string defaultAlias)
    {
        var result = await _engine.GetAllAsync<ExpedienteDetailRow>(new QueryOptions
        {
            TableName = "expediente_archivo", DefaultAlias = defaultAlias, Limit = 1,
            Filters = new Dictionary<string, object> { ["ID_EXPEDIENTE"] = idExpediente },
            Columns = ["ID_EXPEDIENTE AS IdExpediente", "CODIGO_UNICO AS CodigoUnico", "ASUNTO_EXPEDIENTE AS NombreExpediente", "ALEAS_EXPEDIENTE AS AliasExpediente", "ESTADO_EXPEDIENTE AS EstadoExpediente", "TIPO_EXPEDIENTE AS IdTipoExpediente", "id_instrumento AS IdInstrumento", "CODIGO_AREA_TRD AS IdArea", "CODIGO_SERIE_TRD AS IdSerie", "CODIGO_SUB_SERIE_TRD AS IdSubSerie", "NOMBRE_RESPONSABLE_EXPEDIENTE AS NombreResponsable"]
        });
        if (!result.Success) throw new InvalidOperationException("EXPEDIENTE_REPOSITORY_FAILED");
        var row = result.Data.FirstOrDefault();
        return row is null ? null : new ExpedienteDetalleDto { IdExpediente = row.IdExpediente, CodigoUnico = row.CodigoUnico ?? string.Empty, NombreExpediente = row.NombreExpediente, AliasExpediente = row.AliasExpediente, EstadoExpediente = row.EstadoExpediente, IdTipoExpediente = row.IdTipoExpediente, IdInstrumento = row.IdInstrumento, IdArea = row.IdArea, IdSerie = row.IdSerie, IdSubSerie = row.IdSubSerie, IdResponsable = row.IdResponsable, NombreResponsable = row.NombreResponsable };
    }

    private sealed class ExpedienteSearchRow { public int IdExpediente { get; set; } public string? CodigoUnico { get; set; } public string? AliasExpediente { get; set; } public int EstadoExpediente { get; set; } public string? NombreResponsable { get; set; } public string? IdentificacionResponsable { get; set; } }
    private sealed class ExpedienteDetailRow { public int IdExpediente { get; set; } public string? CodigoUnico { get; set; } public string? NombreExpediente { get; set; } public string? AliasExpediente { get; set; } public int EstadoExpediente { get; set; } public int? IdTipoExpediente { get; set; } public int? IdInstrumento { get; set; } public int? IdArea { get; set; } public int? IdSerie { get; set; } public int? IdSubSerie { get; set; } public int? IdResponsable { get; set; } public string? NombreResponsable { get; set; } }
}
