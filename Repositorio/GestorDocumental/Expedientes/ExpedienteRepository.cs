using MiApp.DTOs.DTOs.GestorDocumental.Expedientes;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Expedientes;

public interface IExpedienteRepository
{
    Task<IReadOnlyList<ExpedienteSearchResultDto>> SearchAsync(string texto, int limit, int offset, bool soloActivos, bool incluirCerrados, string defaultAlias);
    Task<ExpedienteDetalleDto?> GetByIdAsync(int idExpediente, string defaultAlias);
    Task<ExpedienteAutocompleteQueryResult> AutocompleteAsync(ExpedienteAutocompleteCampo campo,
        string texto, int limite, IReadOnlyCollection<int>? authorizedAreaIds, string defaultAlias);
}

public sealed record ExpedienteAutocompleteQueryResult(
    IReadOnlyList<ExpedienteAutocompleteItemDto> Items, bool HasMore);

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
        var operation = "read-expediente";
        try
        {
            var result = await _engine.GetAllAsync<ExpedienteDetailRow>(new QueryOptions
            {
                TableName = "expediente_archivo",
                DefaultAlias = defaultAlias,
                Limit = 1,
                Filters = new() { ["ID_EXPEDIENTE"] = idExpediente },
                Columns =
                [
                    "TEMA_EXPEDIENTE AS TemaExpediente",
                    "ASUNTO_EXPEDIENTE AS AsuntoExpediente",
                    "OBSERVACION_EXPEDIENTE AS ObservacionExpediente",
                    "NOMBRE_PERSONA_EXPEDIENTE AS NombreSolicitante",
                    "IDENTIFICACION_PERSONA_EXPEDIENTE AS IdentificacionSolicitante",
                    "NUMERO_DIGITALIZADO_CONTENIDO AS PaginasDigitalizadas",
                    "NUMERO_ELECTRONICO_CONTENIDO AS DocumentosElectronicos",
                    "ID_EXPEDIENTE AS IdExpediente",
                    "CODIGO_UNICO AS CodigoUnico",
                    "CODIGO_UNICO AS NombreExpediente",
                    "ALEAS_EXPEDIENTE AS AliasExpediente",
                    "ESTADO_EXPEDIENTE AS EstadoExpediente",
                    "Estado_Publico_Sub_Expediente AS EstadoPublico",
                    "RA_TIP_EXPE_ID_TIPO_EXPEDIENTE AS IdTipoExpediente",
                    "ID_TIPO_UNIDAD_DOCUMENTAL AS IdTipoUnidadDocumental",
                    "id_instrumento AS IdInstrumento",
                    "Id_tipos_ciclo_archivo AS IdCiclo",
                    "ID_FONDO AS IdFondo",
                    "CODIGO_AREA_TRD AS IdArea",
                    "CODIGO_SERIE_TRD AS IdSerie",
                    "CODIGO_SUB_SERIE_TRD AS IdSubSerie",
                    "FECHA_EXTREMA_INICIAL AS FechaExtremaInicial",
                    "FECHA_EXTREMA_FINAL AS FechaExtremaFinal",
                    "NUMERO_FOLIOS_CONTENIDOS AS NumeroFolios",
                    "NOMBRE_RESPONSABLE_EXPEDIENTE AS NombreResponsable",
                    "IDENFICACION_RESPONSABLE_EXPEDIENTE AS IdentificacionResponsable",
                    "TIPO_UNIDAD_ID_TIPO AS IdUnidadConservacion",
                    "fecha_ret_gestion AS FechaRetencionGestion",
                    "fecha_ret_central AS FechaRetencionCentral",
                    "fecha_registro AS FechaRegistro"
                ]
            });
            if (!result.Success) throw ExpedienteDetailReadException.FromResult(operation, result);
            var row = result.Data.FirstOrDefault();
            if (row is null) return null;

            int? idOrganigrama = null;
            if (row.IdArea is > 0)
            {
                operation = "resolve-organization";
                var organizations = await _engine.GetAllAsync<ExpedienteOrganizationReadRow>(
                    ExpedienteOrganizationReadSupport.Query(row.IdArea.Value, defaultAlias));
                if (!organizations.Success) throw ExpedienteDetailReadException.FromResult(operation, organizations);
                idOrganigrama = ExpedienteOrganizationReadSupport.Resolve(organizations.Data);
            }
            operation = "map-detail";
            return new ExpedienteDetalleDto
            {
                TemaExpediente = row.TemaExpediente,
                AsuntoExpediente = row.AsuntoExpediente,
                ObservacionExpediente = row.ObservacionExpediente,
                NombreSolicitante = row.NombreSolicitante,
                IdentificacionSolicitante = row.IdentificacionSolicitante,
                PaginasDigitalizadas = row.PaginasDigitalizadas,
                DocumentosElectronicos = row.DocumentosElectronicos,
                IdExpediente = row.IdExpediente,
                CodigoUnico = row.CodigoUnico ?? string.Empty,
                NombreExpediente = row.NombreExpediente,
                AliasExpediente = row.AliasExpediente,
                EstadoExpediente = row.EstadoExpediente,
                EstadoPublico = row.EstadoPublico ?? throw new InvalidOperationException("EXPEDIENTE_DETAIL_PUBLIC_STATE_MISSING"),
                IdTipoExpediente = row.IdTipoExpediente,
                IdTipoUnidadDocumental = row.IdTipoUnidadDocumental,
                IdInstrumento = row.IdInstrumento,
                IdCiclo = row.IdCiclo,
                IdFondo = row.IdFondo,
                IdOrganigrama = idOrganigrama,
                IdArea = row.IdArea,
                IdSerie = row.IdSerie,
                IdSubSerie = row.IdSubSerie,
                FechaExtremaInicial = row.FechaExtremaInicial,
                FechaExtremaFinal = row.FechaExtremaFinal,
                NumeroFolios = row.NumeroFolios,
                NombreResponsable = row.NombreResponsable,
                IdentificacionResponsable = row.IdentificacionResponsable,
                IdUnidadConservacion = row.IdUnidadConservacion,
                FechaRetencionGestion = row.FechaRetencionGestion,
                FechaRetencionCentral = row.FechaRetencionCentral,
                RowVersion = row.FechaRegistro is { } date ? ExpedienteRowVersionTokenCodec.Encode(date) : null,
            };
        }
        catch (ExpedienteDetailReadException) { throw; }
        catch (Exception exception) { throw new ExpedienteDetailReadException(operation, exception); }
    }

    public async Task<ExpedienteAutocompleteQueryResult> AutocompleteAsync(
        ExpedienteAutocompleteCampo campo, string texto, int limite,
        IReadOnlyCollection<int>? authorizedAreaIds, string defaultAlias)
    {
        var normalized = texto?.Trim() ?? string.Empty;
        if (normalized.Length < 2) throw new ArgumentException("EXPEDIENTE_AUTOCOMPLETE_TEXT_INVALID", nameof(texto));
        if (authorizedAreaIds is { Count: 0 }) return new([], false);

        var (column, responsible) = campo switch
        {
            ExpedienteAutocompleteCampo.NombreExpediente => ("CODIGO_UNICO", false),
            ExpedienteAutocompleteCampo.AliasExpediente => ("ALEAS_EXPEDIENTE", false),
            ExpedienteAutocompleteCampo.NombreResponsable => ("NOMBRE_RESPONSABLE_EXPEDIENTE", true),
            ExpedienteAutocompleteCampo.IdentificacionResponsable => ("IDENFICACION_RESPONSABLE_EXPEDIENTE", true),
            _ => throw new ArgumentOutOfRangeException(nameof(campo), "EXPEDIENTE_AUTOCOMPLETE_FIELD_INVALID")
        };
        var safeLimit = Math.Clamp(limite, 1, 20);
        var rawSelect = responsible
            ? $"DISTINCT TRIM({column}) AS Valor, TRIM(NOMBRE_RESPONSABLE_EXPEDIENTE) AS NombreResponsable, TRIM(IDENFICACION_RESPONSABLE_EXPEDIENTE) AS IdentificacionResponsable"
            : $"DISTINCT TRIM({column}) AS Valor";
        var conditions = new List<string>
        {
            $"WHERE {column} IS NOT NULL",
            $"AND TRIM({column}) <> ''",
            $"AND {column} LIKE @SearchText ESCAPE '\\\\'"
        };
        var parameters = new Dictionary<string, object>
        {
            ["SearchText"] = EscapeLikePrefix(normalized) + "%"
        };
        if (authorizedAreaIds is not null)
        {
            conditions.Add("AND CODIGO_AREA_TRD IN @AuthorizedAreaIds");
            parameters["AuthorizedAreaIds"] = authorizedAreaIds.Distinct().Order().ToArray();
        }
        if (responsible)
        {
            conditions.Add("AND NOMBRE_RESPONSABLE_EXPEDIENTE IS NOT NULL");
            conditions.Add("AND TRIM(NOMBRE_RESPONSABLE_EXPEDIENTE) <> ''");
            conditions.Add("AND IDENFICACION_RESPONSABLE_EXPEDIENTE IS NOT NULL");
            conditions.Add("AND TRIM(IDENFICACION_RESPONSABLE_EXPEDIENTE) <> ''");
        }

        var result = await _engine.GetAllAsync<ExpedienteAutocompleteRow>(new QueryOptions
        {
            TableName = "expediente_archivo",
            DefaultAlias = defaultAlias,
            RawSelect = rawSelect,
            RawConditions = conditions,
            RawParameters = parameters,
            OrderByFields = responsible
                ? [new OrderByField { Column = column, Direction = "ASC" }, new OrderByField { Column = "IDENFICACION_RESPONSABLE_EXPEDIENTE", Direction = "ASC" }]
                : [new OrderByField { Column = column, Direction = "ASC" }],
            Limit = safeLimit + 1
        });
        if (!result.Success) throw new InvalidOperationException("EXPEDIENTE_AUTOCOMPLETE_REPOSITORY_FAILED");

        var rows = result.Data
            .Where(x => !string.IsNullOrWhiteSpace(x.Valor))
            .Select(x => new
            {
                Valor = x.Valor!.Trim(),
                Nombre = Normalize(x.NombreResponsable),
                Identificacion = Normalize(x.IdentificacionResponsable)
            });
        var items = responsible
            ? rows.GroupBy(x => (x.Nombre?.ToUpperInvariant(), x.Identificacion?.ToUpperInvariant()))
                .Select(group => group.First())
                .OrderBy(x => x.Valor, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Identificacion, StringComparer.OrdinalIgnoreCase)
                .Select(x => new ExpedienteAutocompleteItemDto
                {
                    Valor = x.Valor,
                    Etiqueta = string.IsNullOrWhiteSpace(x.Identificacion) ? x.Valor : $"{x.Valor} — {x.Identificacion}",
                    NombreResponsable = x.Nombre,
                    IdentificacionResponsable = x.Identificacion
                }).ToList()
            : rows.GroupBy(x => x.Valor, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .OrderBy(x => x.Valor, StringComparer.OrdinalIgnoreCase)
                .Select(x => new ExpedienteAutocompleteItemDto { Valor = x.Valor, Etiqueta = x.Valor })
                .ToList();
        return new(items.Take(safeLimit).ToList(), items.Count > safeLimit);
    }

    private static string EscapeLikePrefix(string value) => value
        .Replace("\\", "\\\\")
        .Replace("%", "\\%")
        .Replace("_", "\\_");

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class ExpedienteSearchRow { public int IdExpediente { get; set; } public string? CodigoUnico { get; set; } public string? AliasExpediente { get; set; } public int EstadoExpediente { get; set; } public string? NombreResponsable { get; set; } public string? IdentificacionResponsable { get; set; } }
    private sealed class ExpedienteDetailRow
    {
        public string? TemaExpediente { get; set; }
        public string? AsuntoExpediente { get; set; }
        public string? ObservacionExpediente { get; set; }
        public string? NombreSolicitante { get; set; }
        public string? IdentificacionSolicitante { get; set; }
        public int PaginasDigitalizadas { get; set; }
        public int DocumentosElectronicos { get; set; }
        public int IdExpediente { get; set; }
        public string? CodigoUnico { get; set; }
        public string? NombreExpediente { get; set; }
        public string? AliasExpediente { get; set; }
        public int EstadoExpediente { get; set; }
        public int? EstadoPublico { get; set; }
        public int? IdTipoExpediente { get; set; }
        public int? IdTipoUnidadDocumental { get; set; }
        public int? IdInstrumento { get; set; }
        public int? IdCiclo { get; set; }
        public int? IdFondo { get; set; }
        public int? IdArea { get; set; }
        public int? IdSerie { get; set; }
        public int? IdSubSerie { get; set; }
        public DateTime? FechaExtremaInicial { get; set; }
        public DateTime? FechaExtremaFinal { get; set; }
        public int? NumeroFolios { get; set; }
        public string? NombreResponsable { get; set; }
        public string? IdentificacionResponsable { get; set; }
        public int? IdUnidadConservacion { get; set; }
        public DateTime? FechaRetencionGestion { get; set; }
        public DateTime? FechaRetencionCentral { get; set; }
        public DateTime? FechaRegistro { get; set; }
    }
    private sealed class ExpedienteAutocompleteRow { public string? Valor { get; set; } public string? NombreResponsable { get; set; } public string? IdentificacionResponsable { get; set; } }
}
