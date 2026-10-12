using System.Data;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Expedientes;

public sealed record ExpedienteCreateLookup(
    string TipoExpediente, int RequiereUnidadConservacion,
    string TipoUnidadDocumental, string? UnidadConservacion,
    string Organigrama, string Area, string? Fondo, string Ciclo,
    string Serie, string? SubSerie, string? Responsable,
    string? IdentificacionResponsable, int Disco, string RutaBase,
    string Autor, string Entidad);

public sealed record ExpedienteWriteCommand(
    int UsuarioId, int EmpresaId, string Usuario, string Ip,
    string NombreExpediente, string? AliasExpediente,
    int IdTipoExpediente, int IdTipoUnidadDocumental, int IdInstrumento,
    int IdCiclo, int? IdFondo, int IdOrganigrama, int IdArea,
    int IdSerie, int? IdSubSerie, DateTime FechaExtremaInicial,
    DateTime? FechaExtremaFinal, int NumeroFolios, int? IdResponsable,
    int? IdUnidadConservacion, DateTime? FechaRetencionGestion,
    DateTime? FechaRetencionCentral, ExpedienteCreateLookup Lookup);

public sealed record ExpedienteWriteResult(
    int IdExpediente, int Consecutivo, string CodigoCorto,
    string CodigoUnico, int Disco, string RutaBase);

public sealed record ExpedienteEditRecord(
    int IdExpediente, string CodigoUnico, string? NombreExpediente,
    string? AliasExpediente, int EstadoExpediente, int EstadoPublico,
    int IdUsuarioGestion, int? IdAutoRegistro, int? IdTipoExpediente,
    int? IdTipoUnidadDocumental, int? IdInstrumento, int? IdCiclo,
    int? IdFondo, int? IdOrganigrama, int? IdArea, int? IdSerie,
    int? IdSubSerie, DateTime? FechaExtremaInicial, DateTime? FechaExtremaFinal,
    int? NumeroFolios, string? NombreResponsable, string? IdentificacionResponsable, int? IdResponsable,
    int? IdUnidadConservacion, DateTime? FechaRetencionGestion,
    DateTime? FechaRetencionCentral, DateTime? FechaRegistro);

public sealed record ExpedienteEditCommand(
    int IdExpediente, int UsuarioId, int EmpresaId, string Usuario, string Ip,
    string NombreExpediente, string? AliasExpediente, int IdTipoExpediente,
    int IdTipoUnidadDocumental, int IdInstrumento, int IdCiclo, int? IdFondo,
    int IdOrganigrama, int IdArea, int IdSerie, int? IdSubSerie,
    DateTime FechaExtremaInicial, DateTime? FechaExtremaFinal, int NumeroFolios,
    int? IdResponsable, int? IdUnidadConservacion, DateTime? FechaRetencionGestion,
    DateTime? FechaRetencionCentral, DateTime ExpectedVersion,
    string? ResponsibleName, string? ResponsibleIdentification,
    ExpedienteCreateLookup Lookup, string CodigoUnico = "");

public sealed record ExpedienteEditResult(int IdExpediente, string CodigoUnico, bool Updated);

public sealed record ExpedienteResponsibleLookup(string Name, string Identification);

public interface IExpedienteWriteRepository
{
    Task<ExpedienteEditRecord?> GetForEditAsync(int idExpediente, string alias,
        CancellationToken cancellationToken);

    Task<ExpedienteCreateLookup?> ResolveLookupAsync(
        int idTipoExpediente, int idTipoUnidadDocumental, int idInstrumento,
        int idCiclo, int? idFondo, int idOrganigrama, int idArea,
        int idSerie, int? idSubSerie, int? idResponsable,
        int? idUnidadConservacion, int empresaId, int usuarioId,
        string alias, CancellationToken cancellationToken);

    Task<ExpedienteResponsibleLookup?> ResolveResponsibleAsync(
        int idResponsable, string alias, CancellationToken cancellationToken);

    Task<ExpedienteWriteResult> CreateAsync(
        ExpedienteWriteCommand command, string alias,
        Func<ExpedienteWriteResult, CancellationToken, Task<string>> initializeXml,
        Func<string, CancellationToken, Task> compensateXml,
        CancellationToken cancellationToken);

    Task<ExpedienteEditResult> UpdateAsync(ExpedienteEditCommand command, string alias,
        CancellationToken cancellationToken);
}

public sealed class ExpedienteWriteRepository : IExpedienteWriteRepository
{
    private readonly IDapperCrudEngine _engine;
    private readonly IDapperCrudTransactionalEngine _transactional;
    private readonly IDbConnectionFactory _connections;

    public ExpedienteWriteRepository(IDapperCrudEngine engine,
        IDapperCrudTransactionalEngine transactional, IDbConnectionFactory connections)
    {
        _engine = engine;
        _transactional = transactional;
        _connections = connections;
    }

    public async Task<ExpedienteEditRecord?> GetForEditAsync(int idExpediente, string alias,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await _engine.GetAllAsync<ExpedienteEditRow>(new QueryOptions
        {
            TableName = "expediente_archivo",
            DefaultAlias = alias,
            Filters = new() { ["ID_EXPEDIENTE"] = idExpediente },
            Columns =
            [
                "ID_EXPEDIENTE AS IdExpediente",
                "CODIGO_UNICO AS CodigoUnico",
                "TEMA_EXPEDIENTE AS NombreExpediente",
                "ALEAS_EXPEDIENTE AS AliasExpediente",
                "ESTADO_EXPEDIENTE AS EstadoExpediente",
                "Estado_Publico_Sub_Expediente AS EstadoPublico",
                "ID_USUARIO_GESTION AS IdUsuarioGestion",
                "ra_auto_registro_expediente_id_auto_registro AS IdAutoRegistro",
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
            ],
            Limit = 1
        });
        if (!result.Success) throw new InvalidOperationException("EXPEDIENTE_EDIT_READ_FAILED");
        var row = result.Data.FirstOrDefault();
        if (row is null) return null;

        int? idOrganigrama = null;
        if (row.IdArea is > 0)
        {
            var organizations = await _engine.GetAllAsync<OrganizationIdRow>(new QueryOptions
            {
                TableName = "areas_depart_radicacion",
                DefaultAlias = alias,
                Filters = new() { ["Codigo_Area"] = row.IdArea.Value },
                Columns = ["Registro_Organigrama_Id_Organigrama AS IdOrganigrama"],
                Limit = 2
            });
            if (!organizations.Success) throw new InvalidOperationException("EXPEDIENTE_ORGANIZATION_READ_FAILED");
            var ids = organizations.Data.Select(x => x.IdOrganigrama).Where(x => x > 0).Distinct().ToList();
            if (ids.Count == 1) idOrganigrama = ids[0];
        }
        int? idResponsable = null;
        if (!string.IsNullOrWhiteSpace(row?.IdentificacionResponsable))
        {
            var responsables = await _engine.GetAllAsync<ResponsibleIdRow>(new QueryOptions
            {
                TableName = "remit_dest_interno",
                DefaultAlias = alias,
                Filters = new()
                {
                    ["IDENTIFICACION"] = row.IdentificacionResponsable.Trim(),
                    ["Estado_Usuario"] = 1
                },
                Columns = ["id_Remit_Dest_Int AS IdResponsable"],
                Limit = 2
            });
            if (!responsables.Success) throw new InvalidOperationException("EXPEDIENTE_RESPONSIBLE_READ_FAILED");
            var ids = responsables.Data.Select(x => x.IdResponsable).Where(x => x > 0).Distinct().ToList();
            if (ids.Count == 1) idResponsable = ids[0];
        }
        return new ExpedienteEditRecord(
            row.IdExpediente, row.CodigoUnico ?? string.Empty, row.NombreExpediente,
            row.AliasExpediente, row.EstadoExpediente, row.EstadoPublico,
            row.IdUsuarioGestion, row.IdAutoRegistro, row.IdTipoExpediente,
            row.IdTipoUnidadDocumental, row.IdInstrumento, row.IdCiclo, row.IdFondo,
            idOrganigrama, row.IdArea, row.IdSerie, row.IdSubSerie,
            row.FechaExtremaInicial, row.FechaExtremaFinal, row.NumeroFolios,
            row.NombreResponsable, row.IdentificacionResponsable, idResponsable, row.IdUnidadConservacion,
            row.FechaRetencionGestion, row.FechaRetencionCentral, row.FechaRegistro);
    }

    public async Task<ExpedienteCreateLookup?> ResolveLookupAsync(
        int idTipoExpediente, int idTipoUnidadDocumental, int idInstrumento,
        int idCiclo, int? idFondo, int idOrganigrama, int idArea,
        int idSerie, int? idSubSerie, int? idResponsable,
        int? idUnidadConservacion, int empresaId, int usuarioId,
        string alias, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var type = await OneAsync<ExpedienteTypeLookup>("ra_tipo_expediente", alias,
            new() { ["ID_TIPO_EXPEDIENTE"] = idTipoExpediente, ["ESTADO_TIPO"] = 1 },
            ["NOMBRE_TIPO_EXPEDIENTE AS Name", "REQUIERE_UNIDAD_CONSERVACION AS RequiresUnit"]);
        var documentType = await OneAsync<NameLookup>("tipos_unidad_documental", alias,
            new() { ["ID_TIPO_UNIDAD_DOCUMENTAL"] = idTipoUnidadDocumental },
            ["NOMBRE_TIPO_UNIDAD_DOCUMENTAL AS Name"]);
        var instrument = await OneAsync<InstrumentLookup>("ra_registro_instrumento_archivistico", alias,
            new() { ["id_instrumento"] = idInstrumento, ["Estado_instrumento"] = 1,
                ["registro_organigrama_ID_ORGANIGRAMA"] = idOrganigrama },
            ["id_instrumento AS Id", "id_tipo_instrumento AS Type"]);
        NameLookup? cycle = null;
        if (instrument is not null)
        {
            cycle = await OneAsync<NameLookup>("ra_de_tipos_ciclos_archivo", alias,
                new() { ["Id_tipos_ciclo_archivo"] = idCiclo,
                    ["estado_ciclo_archivo"] = instrument.Type },
                ["Nombre_Tipo_ciclo_archivo AS Name"]);
        }
        var organization = await OneAsync<NameLookup>("registro_organigrama", alias,
            new() { ["ID_ORGANIGRAMA"] = idOrganigrama, ["ESTADO_ORGANIGRAMA"] = 1 },
            ["NOMBRE_ORGANIGRAMA AS Name"]);
        var area = await OneAsync<NameLookup>("areas_depart_radicacion", alias,
            new() { ["Codigo_Area"] = idArea, ["Registro_Organigrama_Id_Organigrama"] = idOrganigrama,
                ["Estado_Area"] = 1 }, ["Nombre_Area AS Name"]);
        var series = await OneAsync<NameLookup>("series_documentales", alias,
            new() { ["Id_Series"] = idSerie,
                ["Ra_registro_instrumento_archivistico_id_instrumento"] = idInstrumento,
                ["Areas_Depart_Radicacion_Codigo_Area"] = idArea }, ["NOMBRE_SERIE AS Name"]);
        if (type is null || documentType is null || instrument is null || cycle is null
            || organization is null || area is null || series is null) return null;

        NameLookup? subseries = null;
        if (idSubSerie is > 0)
        {
            subseries = await OneAsync<NameLookup>("subseries_documentales", alias,
                new() { ["Id_SubSeries"] = idSubSerie.Value,
                    ["Series_Documentales_Id_Series"] = idSerie }, ["NOMBRE_SUB_SERIE AS Name"]);
            if (subseries is null) return null;
        }
        var unit = idUnidadConservacion is > 0
            ? await OneAsync<NameLookup>("tipo_unidad_conservacion", alias,
                new() { ["ID_TIPO_UNIDAD"] = idUnidadConservacion.Value,
                    ["ACTIVO_PARA_EXPEDIENTE"] = 1 }, ["NOMBRE_TIPO_UNIDAD AS Name"])
            : null;
        if (type.RequiresUnit == 1 && unit is null) return null;
        var fondo = idFondo is > 0
            ? await OneAsync<NameLookup>("ra_de_fondo_documental", alias,
                new() { ["Id_fondo_documental"] = idFondo.Value, ["estado_ciclo_archivo"] = 1 },
                ["Nombre_fondo_documental AS Name"])
            : null;
        if (idFondo is > 0 && fondo is null) return null;
        var responsible = idResponsable is > 0
            ? await OneAsync<PersonLookup>("remit_dest_interno", alias,
                new() { ["id_Remit_Dest_Int"] = idResponsable.Value, ["Estado_Usuario"] = 1 },
                ["Nombre_Remitente AS Name", "IDENTIFICACION AS Identification"])
            : null;
        if (idResponsable is > 0 && responsible is null) return null;
        var route = await OneAsync<RouteLookup>("ra_ruta_expediente", alias, [], ["DISCO AS Disk", "RUTA AS Path"]);
        var author = await OneAsync<PersonLookup>("remit_dest_interno", alias,
            new() { ["id_Remit_Dest_Int"] = usuarioId }, ["Nombre_Remitente AS Name", "Cargo_Remite AS Identification"]);
        var company = await OneAsync<NameLookup>("empresa_gestion_documental", alias,
            new() { ["ID_EMPRESA"] = empresaId }, ["RAZON_SOCIAL_EMPRESA AS Name"]);
        if (route is null || string.IsNullOrWhiteSpace(route.Path) || author is null || company is null) return null;

        return new(type.Name!, type.RequiresUnit, documentType.Name!, unit?.Name,
            organization.Name!, area.Name!, fondo?.Name, cycle.Name!, series.Name!,
            subseries?.Name, responsible?.Name, responsible?.Identification,
            route.Disk, route.Path!, author.Name!, company.Name!);
    }

    public async Task<ExpedienteResponsibleLookup?> ResolveResponsibleAsync(
        int idResponsable, string alias, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (idResponsable <= 0) return null;

        var result = await _engine.GetAllAsync<PersonLookup>(new QueryOptions
        {
            TableName = "remit_dest_interno",
            DefaultAlias = alias,
            Filters = new()
            {
                ["id_Remit_Dest_Int"] = idResponsable,
                ["Estado_Usuario"] = 1
            },
            Columns = ["Nombre_Remitente AS Name", "IDENTIFICACION AS Identification"],
            Limit = 2
        });
        if (!result.Success)
            throw new InvalidOperationException("EXPEDIENTE_RESPONSIBLE_READ_FAILED");

        var matches = result.Data
            .Where(item => !string.IsNullOrWhiteSpace(item.Name)
                && !string.IsNullOrWhiteSpace(item.Identification))
            .Select(item => new ExpedienteResponsibleLookup(item.Name!.Trim(), item.Identification!.Trim()))
            .Distinct()
            .ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    public async Task<ExpedienteWriteResult> CreateAsync(
        ExpedienteWriteCommand command, string alias,
        Func<ExpedienteWriteResult, CancellationToken, Task<string>> initializeXml,
        Func<string, CancellationToken, Task> compensateXml,
        CancellationToken cancellationToken)
    {
        string? xmlPath = null;
        using var connection = await _connections.GetOpenConnectionAsync(alias);
        using var transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            var sequenceQuery = new QueryOptions
            {
                TableName = "ra_consecutivo_expediente_archivo", DefaultAlias = alias,
                Columns = ["CONSECUTIVO_EXPEDIENTE AS Value"], Limit = 1,
                LockMode = QueryLockMode.ForUpdate
            };
            var sequenceResult = await _engine.GetAllBeginTransAsync<IntLookup>(sequenceQuery, connection, transaction, true);
            if (!sequenceResult.Success || sequenceResult.Data.FirstOrDefault() is not { } sequence)
                throw new InvalidOperationException("EXPEDIENTE_SEQUENCE_UNAVAILABLE");
            var consecutive = checked(sequence.Value + 1);
            var year = DateTime.UtcNow.ToString("yy");
            var shortCode = $"{year}-{command.EmpresaId}-{command.UsuarioId}-{consecutive}";
            var uniqueCode = year + consecutive.ToString().PadLeft(8, '0');

            var insert = InsertOptions("expediente_archivo", "ID_EXPEDIENTE", new()
            {
                ["CONSECUTIVO_EXPEDIENTE"] = 0, ["CODIGO_LARGO"] = shortCode,
                ["CODIGO_UNICO"] = uniqueCode, ["ID_USUARIO_GESTION"] = command.UsuarioId,
                ["FECHA_CREACION"] = DateTime.UtcNow.Date, ["FECHA_EXTREMA_INICIAL"] = command.FechaExtremaInicial.Date,
                ["FECHA_EXTREMA_FINAL"] = command.FechaExtremaFinal?.Date, ["TEMA_EXPEDIENTE"] = command.NombreExpediente,
                ["TIPO_EXPEDIENTE"] = command.IdTipoExpediente, ["MODULO_PRODUCTOR"] = "DOCUARCHI_API",
                ["ID_EMPRESA_EXPEDIENTE"] = command.EmpresaId, ["NUMERO_FOLIOS_CONTENIDOS"] = command.NumeroFolios,
                ["NOMBRE_AREA_TRD"] = command.Lookup.Area, ["CODIGO_AREA_TRD"] = command.IdArea,
                ["NOMBRE_SERIE_TRD"] = command.Lookup.Serie, ["CODIGO_SERIE_TRD"] = command.IdSerie,
                ["NOMBRE_SUBSERIE_TRD"] = command.Lookup.SubSerie, ["CODIGO_SUB_SERIE_TRD"] = command.IdSubSerie,
                ["ASUNTO_EXPEDIENTE"] = command.NombreExpediente, ["RA_TIP_EXPE_ID_TIPO_EXPEDIENTE"] = command.IdTipoExpediente,
                ["NUMERO_DIGITALIZADO_CONTENIDO"] = 0, ["NUMERO_ELECTRONICO_CONTENIDO"] = 0,
                ["TIPO_UNIDAD_ID_TIPO"] = command.IdUnidadConservacion,
                ["TIPO_UNIDAD_CONSERVACION"] = command.Lookup.UnidadConservacion,
                ["ID_TIPO_UNIDAD_DOCUMENTAL"] = command.IdTipoUnidadDocumental,
                ["NOMBRE_TIPO_UNIDAD_DOCUMENTAL"] = command.Lookup.TipoUnidadDocumental,
                ["ESTADO_ARCHIVO_EXPEDIENTE"] = 0, ["ID_FONDO"] = command.IdFondo,
                ["NOMBRE_FONDO"] = command.Lookup.Fondo, ["Id_tipos_ciclo_archivo"] = command.IdCiclo,
                ["NOMBRE_CICLO_ARCHIVO"] = command.Lookup.Ciclo, ["NOMBRE_RESPONSABLE_EXPEDIENTE"] = command.Lookup.Responsable,
                ["IDENFICACION_RESPONSABLE_EXPEDIENTE"] = command.Lookup.IdentificacionResponsable,
                ["ALEAS_EXPEDIENTE"] = command.AliasExpediente, ["Estado_Publico_Sub_Expediente"] = 0,
                ["expediente_relacion_producion"] = 0, ["fecha_ret_central"] = command.FechaRetencionCentral,
                ["fecha_ret_gestion"] = command.FechaRetencionGestion, ["id_instrumento"] = command.IdInstrumento,
                ["fecha_registro"] = DateTime.UtcNow, ["GABINETE_PRODUCION"] = "PRODUCIONDOC",
                ["estado_expediente_electronico"] = 2, ["ID_DISCO"] = command.Lookup.Disco
            });
            var inserted = await _transactional.InsertLongBeginTransV2Async(insert, connection, transaction, cancellationToken);
            if (!inserted.Success || inserted.Data.FirstOrDefault() is not > 0)
                throw new InvalidOperationException("EXPEDIENTE_INSERT_FAILED");
            var result = new ExpedienteWriteResult(checked((int)inserted.Data.First()), consecutive,
                shortCode, uniqueCode, command.Lookup.Disco, command.Lookup.RutaBase);

            var sequenceUpdate = await _transactional.UpdateExactBeginTransV2Async(new QueryOptions
            {
                TableName = "ra_consecutivo_expediente_archivo",
                UpdateValues = new() { ["CONSECUTIVO_EXPEDIENTE"] = consecutive },
                Filters = new() { ["CONSECUTIVO_EXPEDIENTE"] = sequence.Value }
            }, connection, transaction, cancellationToken);
            if (!sequenceUpdate.Success || sequenceUpdate.Data.FirstOrDefault() != true)
                throw new InvalidOperationException("EXPEDIENTE_SEQUENCE_UPDATE_FAILED");

            var log = InsertOptions("ra_log_expediente", string.Empty, new()
            {
                ["desc_op"] = "CREA EXPEDIENTE", ["USER_OPER"] = command.Usuario,
                ["ID_USER"] = command.UsuarioId, ["DATE_TRANS"] = DateTime.UtcNow.Date,
                ["ID_UNIDAD"] = result.IdExpediente, ["IP_TRANS"] = command.Ip,
                ["HORA_REGISTRO"] = DateTime.UtcNow, ["MODULO_REGISTRO"] = "DOCUARCHI_API",
                ["CAMPOS"] = "CREACION EXPEDIENTE"
            });
            var logged = await _transactional.InsertExactBeginTransV2Async(log, connection, transaction, cancellationToken);
            if (!logged.Success || logged.Data.FirstOrDefault() <= 0)
                throw new InvalidOperationException("EXPEDIENTE_LOG_FAILED");

            xmlPath = await initializeXml(result, cancellationToken);
            transaction.Commit();
            return result;
        }
        catch
        {
            try { transaction.Rollback(); } catch { }
            if (!string.IsNullOrWhiteSpace(xmlPath))
                try { await compensateXml(xmlPath, CancellationToken.None); } catch { }
            throw;
        }
    }

    public async Task<ExpedienteEditResult> UpdateAsync(ExpedienteEditCommand command, string alias,
        CancellationToken cancellationToken)
    {
        var codigoUnico = command.CodigoUnico;
        if (string.IsNullOrWhiteSpace(codigoUnico))
        {
            var current = await GetForEditAsync(command.IdExpediente, alias, cancellationToken);
            codigoUnico = current?.CodigoUnico ?? string.Empty;
        }

        using var connection = await _connections.GetOpenConnectionAsync(alias);
        using var transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            var update = await _transactional.UpdateExactBeginTransV2Async(new QueryOptions
            {
                TableName = "expediente_archivo",
                Filters = new()
                {
                    ["ID_EXPEDIENTE"] = command.IdExpediente,
                    ["fecha_registro"] = command.ExpectedVersion
                },
                UpdateValues = new()
                {
                    ["FECHA_EXTREMA_INICIAL"] = command.FechaExtremaInicial.Date,
                    ["FECHA_EXTREMA_FINAL"] = command.FechaExtremaFinal?.Date,
                    ["TEMA_EXPEDIENTE"] = command.NombreExpediente,
                    ["NOMBRE_AREA_TRD"] = command.Lookup.Area,
                    ["CODIGO_AREA_TRD"] = command.IdArea,
                    ["NOMBRE_SERIE_TRD"] = command.Lookup.Serie,
                    ["CODIGO_SERIE_TRD"] = command.IdSerie,
                    ["NOMBRE_SUBSERIE_TRD"] = command.Lookup.SubSerie,
                    ["CODIGO_SUB_SERIE_TRD"] = command.IdSubSerie,
                    ["ASUNTO_EXPEDIENTE"] = command.NombreExpediente,
                    ["RA_TIP_EXPE_ID_TIPO_EXPEDIENTE"] = command.IdTipoExpediente,
                    ["TIPO_EXPEDIENTE"] = command.IdTipoExpediente,
                    ["NUMERO_FOLIOS_CONTENIDOS"] = command.NumeroFolios,
                    ["TIPO_UNIDAD_ID_TIPO"] = command.IdUnidadConservacion,
                    ["TIPO_UNIDAD_CONSERVACION"] = command.Lookup.UnidadConservacion,
                    ["ID_TIPO_UNIDAD_DOCUMENTAL"] = command.IdTipoUnidadDocumental,
                    ["NOMBRE_TIPO_UNIDAD_DOCUMENTAL"] = command.Lookup.TipoUnidadDocumental,
                    ["ID_FONDO"] = command.IdFondo,
                    ["NOMBRE_FONDO"] = command.Lookup.Fondo,
                    ["Id_tipos_ciclo_archivo"] = command.IdCiclo,
                    ["NOMBRE_CICLO_ARCHIVO"] = command.Lookup.Ciclo,
                    ["NOMBRE_RESPONSABLE_EXPEDIENTE"] = command.ResponsibleName,
                    ["IDENFICACION_RESPONSABLE_EXPEDIENTE"] = command.ResponsibleIdentification,
                    ["ALEAS_EXPEDIENTE"] = command.AliasExpediente,
                    ["fecha_ret_central"] = command.FechaRetencionCentral,
                    ["fecha_ret_gestion"] = command.FechaRetencionGestion,
                    ["id_instrumento"] = command.IdInstrumento,
                    ["fecha_registro"] = NextVersion(command.ExpectedVersion)
                }
            }, connection, transaction, cancellationToken);
            if (!update.Success)
                throw new InvalidOperationException("EXPEDIENTE_UPDATE_FAILED");
            if (update.Data.FirstOrDefault() != true)
            {
                transaction.Rollback();
                return new ExpedienteEditResult(command.IdExpediente, string.Empty, false);
            }

            var log = InsertOptions("ra_log_expediente", string.Empty, new()
            {
                ["desc_op"] = "EDITA UNIDAD",
                ["USER_OPER"] = command.Usuario,
                ["ID_USER"] = command.UsuarioId,
                ["DATE_TRANS"] = DateTime.UtcNow.Date,
                ["ID_UNIDAD"] = command.IdExpediente,
                ["IP_TRANS"] = command.Ip,
                ["HORA_REGISTRO"] = DateTime.UtcNow,
                ["MODULO_REGISTRO"] = "DOCUARCHI_API",
                ["CAMPOS"] = "EDICION EXPEDIENTE"
            });
            var logged = await _transactional.InsertExactBeginTransV2Async(log, connection, transaction, cancellationToken);
            if (!logged.Success || logged.Data.FirstOrDefault() <= 0)
                throw new InvalidOperationException("EXPEDIENTE_LOG_FAILED");

            transaction.Commit();
            return new ExpedienteEditResult(command.IdExpediente, codigoUnico, true);
        }
        catch
        {
            try { transaction.Rollback(); } catch { }
            throw;
        }
    }

    private async Task<T?> OneAsync<T>(string table, string alias,
        Dictionary<string, object> filters, List<string> columns) where T : class
    {
        var result = await _engine.GetAllAsync<T>(new QueryOptions
        {
            TableName = table, DefaultAlias = alias, Filters = filters,
            Columns = columns, Limit = 1
        });
        if (!result.Success) throw new InvalidOperationException("EXPEDIENTE_LOOKUP_FAILED");
        return result.Data.FirstOrDefault();
    }

    private static QueryOptions InsertOptions(string table, string identity, Dictionary<string, object?> values) => new()
    {
        TableName = table, IdentityColumn = identity,
        CampoParameterRegla = values.Keys.Select(x => new CampoParameterRegla
        {
            Nombre = x, CampoTipo = new CampoTipo { Tipo = "object" }
        }).ToList(),
        ReglasValidacionCampo = values
    };

    internal static DateTime NextVersion(DateTime expected)
    {
        var now = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
        var minimum = expected.AddSeconds(1);
        return now > minimum ? now : minimum;
    }

    private sealed class NameLookup { public string? Name { get; init; } }
    private sealed class ExpedienteTypeLookup { public string? Name { get; init; } public int RequiresUnit { get; init; } }
    private sealed class ResponsibleIdRow { public int IdResponsable { get; init; } }
    private sealed class OrganizationIdRow { public int IdOrganigrama { get; init; } }
    private sealed class InstrumentLookup { public int Id { get; init; } public int Type { get; init; } }
    private sealed class PersonLookup { public string? Name { get; init; } public string? Identification { get; init; } }
    private sealed class RouteLookup { public int Disk { get; init; } public string? Path { get; init; } }
    private sealed class IntLookup { public int Value { get; init; } }
    private sealed class ExpedienteEditRow
    {
        public int IdExpediente { get; init; }
        public string? CodigoUnico { get; init; }
        public string? NombreExpediente { get; init; }
        public string? AliasExpediente { get; init; }
        public int EstadoExpediente { get; init; }
        public int EstadoPublico { get; init; }
        public int IdUsuarioGestion { get; init; }
        public int? IdAutoRegistro { get; init; }
        public int? IdTipoExpediente { get; init; }
        public int? IdTipoUnidadDocumental { get; init; }
        public int? IdInstrumento { get; init; }
        public int? IdCiclo { get; init; }
        public int? IdFondo { get; init; }
        public int? IdOrganigrama { get; init; }
        public int? IdArea { get; init; }
        public int? IdSerie { get; init; }
        public int? IdSubSerie { get; init; }
        public DateTime? FechaExtremaInicial { get; init; }
        public DateTime? FechaExtremaFinal { get; init; }
        public int? NumeroFolios { get; init; }
        public string? NombreResponsable { get; init; }
        public string? IdentificacionResponsable { get; init; }
        public int? IdUnidadConservacion { get; init; }
        public DateTime? FechaRetencionGestion { get; init; }
        public DateTime? FechaRetencionCentral { get; init; }
        public DateTime? FechaRegistro { get; init; }
    }
}
