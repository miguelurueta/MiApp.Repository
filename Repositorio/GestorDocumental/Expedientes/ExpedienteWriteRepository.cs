using System.Data;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Expedientes;

public sealed record ExpedienteCreateLookup(
    string TipoExpediente, int RequiereUnidadConservacion,
    string TipoUnidadDocumental, string? UnidadConservacion,
    string Organigrama, string Area, string? Fondo, string Ciclo,
    string Serie, string? SubSerie, int Disco, string RutaBase,
    string Autor, string Entidad);

public sealed record ExpedienteWriteCommand(
    int UsuarioId, int EmpresaId, string Usuario, string Ip,
    string NombreExpediente, string? AliasExpediente,
    int IdTipoExpediente, int IdTipoUnidadDocumental, int IdInstrumento,
    int IdCiclo, int? IdFondo, int IdOrganigrama, int IdArea,
    int IdSerie, int? IdSubSerie, DateTime FechaExtremaInicial,
    DateTime? FechaExtremaFinal, int NumeroFolios,
    string? ResponsibleName, string? ResponsibleIdentification,
    int? IdUnidadConservacion, DateTime? FechaRetencionGestion,
    DateTime? FechaRetencionCentral, ExpedienteCreateLookup Lookup,
    string? TemaExpediente = null, string? AsuntoExpediente = null,
    string? ObservacionExpediente = null, string? NombreSolicitante = null,
    string? IdentificacionSolicitante = null);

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
    int? NumeroFolios, string? NombreResponsable, string? IdentificacionResponsable,
    int? IdUnidadConservacion, DateTime? FechaRetencionGestion,
    DateTime? FechaRetencionCentral, DateTime? FechaRegistro,
    string? TemaExpediente = null, string? AsuntoExpediente = null, string? ObservacionExpediente = null, string? NombreSolicitante = null, string? IdentificacionSolicitante = null,
    int PaginasDigitalizadas = 0, int DocumentosElectronicos = 0);

public sealed record ExpedienteEditCommand(
    int IdExpediente, int UsuarioId, int EmpresaId, string Usuario, string Ip,
    string NombreExpediente, string? AliasExpediente, int IdTipoExpediente,
    int IdTipoUnidadDocumental, int IdInstrumento, int IdCiclo, int? IdFondo,
    int IdOrganigrama, int IdArea, int IdSerie, int? IdSubSerie,
    DateTime FechaExtremaInicial, DateTime? FechaExtremaFinal, int NumeroFolios,
    int? IdUnidadConservacion, DateTime? FechaRetencionGestion,
    DateTime? FechaRetencionCentral, DateTime ExpectedVersion,
    string? ResponsibleName, string? ResponsibleIdentification,
    ExpedienteCreateLookup Lookup, string CodigoUnico = "",
    ExpedienteDescriptionWrite? Descriptions = null);

public sealed record ExpedienteDescriptionWrite(
    string? TemaExpediente, string? AsuntoExpediente, string? ObservacionExpediente, string? NombreSolicitante, string? IdentificacionSolicitante);

public sealed record ExpedienteEditResult(int IdExpediente, string CodigoUnico, bool Updated);

public interface IExpedienteWriteRepository
{
    Task<ExpedienteEditRecord?> GetForEditAsync(int idExpediente, string alias,
        CancellationToken cancellationToken);

    Task<ExpedienteCreateLookup?> ResolveLookupAsync(
        int idTipoExpediente, int idTipoUnidadDocumental, int idInstrumento,
        int idCiclo, int? idFondo, int idOrganigrama, int idArea,
        int idSerie, int? idSubSerie,
        int? idUnidadConservacion, int empresaId, int usuarioId,
        string alias, CancellationToken cancellationToken);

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
                "CODIGO_UNICO AS NombreExpediente",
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
                "TEMA_EXPEDIENTE AS TemaExpediente",
                "ASUNTO_EXPEDIENTE AS AsuntoExpediente",
                "OBSERVACION_EXPEDIENTE AS ObservacionExpediente",
                "NOMBRE_PERSONA_EXPEDIENTE AS NombreSolicitante",
                "IDENTIFICACION_PERSONA_EXPEDIENTE AS IdentificacionSolicitante",
                "NUMERO_DIGITALIZADO_CONTENIDO AS PaginasDigitalizadas",
                "NUMERO_ELECTRONICO_CONTENIDO AS DocumentosElectronicos",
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
        return new ExpedienteEditRecord(
            row.IdExpediente, row.CodigoUnico ?? string.Empty, row.NombreExpediente,
            row.AliasExpediente, row.EstadoExpediente, row.EstadoPublico,
            row.IdUsuarioGestion, row.IdAutoRegistro, row.IdTipoExpediente,
            row.IdTipoUnidadDocumental, row.IdInstrumento, row.IdCiclo, row.IdFondo,
            idOrganigrama, row.IdArea, row.IdSerie, row.IdSubSerie,
            row.FechaExtremaInicial, row.FechaExtremaFinal, row.NumeroFolios,
            row.NombreResponsable, row.IdentificacionResponsable, row.IdUnidadConservacion,
            row.FechaRetencionGestion, row.FechaRetencionCentral, row.FechaRegistro,
            row.TemaExpediente, row.AsuntoExpediente, row.ObservacionExpediente, row.NombreSolicitante, row.IdentificacionSolicitante,
            row.PaginasDigitalizadas, row.DocumentosElectronicos);
    }

    public async Task<ExpedienteCreateLookup?> ResolveLookupAsync(
        int idTipoExpediente, int idTipoUnidadDocumental, int idInstrumento,
        int idCiclo, int? idFondo, int idOrganigrama, int idArea,
        int idSerie, int? idSubSerie,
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
                ["Estado_Area"] = 1, ["Estado_Publico_Area"] = 1 }, ["Nombre_Area AS Name"]);
        var series = await OneAsync<NameLookup>("series_documentales", alias,
            new() { ["Id_Series"] = idSerie,
                ["Ra_registro_instrumento_archivistico_id_instrumento"] = idInstrumento,
                ["Areas_Depart_Radicacion_Codigo_Area"] = idArea,
                ["Estado_Publico_Serie"] = 1 }, ["NOMBRE_SERIE AS Name"]);
        if (type is null || documentType is null || instrument is null || cycle is null
            || organization is null || area is null || series is null) return null;

        NameLookup? subseries = null;
        if (idSubSerie is > 0)
        {
            subseries = await OneAsync<NameLookup>("subseries_documentales", alias,
                new() { ["Id_SubSeries"] = idSubSerie.Value,
                    ["Series_Documentales_Id_Series"] = idSerie,
                    ["Ra_registro_instrumento_archivistico_id_instrumento"] = idInstrumento,
                    ["Estado_SubSerie"] = 1,
                    ["Estado_Publico_Sub_Serie"] = 1 }, ["Nombre_Subserie AS Name"]);
            if (subseries is null) return null;
        }
        var unit = idUnidadConservacion is > 0
            ? await OneAsync<NameLookup>("tipo_unidad_conservacion", alias,
                new() { ["ID_TIPO_UNIDAD"] = idUnidadConservacion.Value,
                    ["ACTIVO_PARA_EXPEDIENTE"] = 1 }, ["NOMBRE_TIPO_UNIDAD AS Name"])
            : null;
        if (type.RequiresUnit == 1 && unit is null) return null;
        if (idUnidadConservacion is > 0 && unit is null) return null;
        var fondo = idFondo is > 0
            ? await OneAsync<NameLookup>("ra_de_fondo_documental", alias,
                new() { ["Id_fondo_documental"] = idFondo.Value, ["estado_ciclo_archivo"] = 1 },
                ["Nombre_fondo_documental AS Name"])
            : null;
        if (idFondo is > 0 && fondo is null) return null;
        var route = await OneAsync<RouteLookup>("ra_ruta_expediente", alias, [], ["DISCO AS Disk", "RUTA AS Path"]);
        var author = await OneAsync<PersonLookup>("remit_dest_interno", alias,
            new() { ["id_Remit_Dest_Int"] = usuarioId }, ["Nombre_Remitente AS Name", "Cargo_Remite AS Identification"]);
        var company = await OneAsync<NameLookup>("empresa_gestion_documental", alias,
            new() { ["ID_EMPRESA"] = empresaId }, ["RAZON_SOCIAL_EMPRESA AS Name"]);
        if (route is null || string.IsNullOrWhiteSpace(route.Path) || author is null || company is null) return null;

        return new(type.Name!, type.RequiresUnit, documentType.Name!, unit?.Name,
            organization.Name!, area.Name!, fondo?.Name, cycle.Name!, series.Name!,
            subseries?.Name, route.Disk, route.Path!, author.Name!, company.Name!);
    }

    public async Task<ExpedienteWriteResult> CreateAsync(
        ExpedienteWriteCommand command, string alias,
        Func<ExpedienteWriteResult, CancellationToken, Task<string>> initializeXml,
        Func<string, CancellationToken, Task> compensateXml,
        CancellationToken cancellationToken)
    {
        if ((command.NombreExpediente?.Length ?? 0) > 70)
            throw new ArgumentException("EXPEDIENTE_NAME_INVALID", nameof(command));
        string? xmlPath = null;
        IDbConnection? connection = null;
        IDbTransaction? transaction = null;
        var operation = "open-connection";
        var technicalCode = "EXPEDIENTE_CONNECTION_FAILED";
        ExpedienteWriteException? failure = null;
        try
        {
            connection = await _connections.GetOpenConnectionAsync(alias);
            operation = "begin-transaction";
            technicalCode = "EXPEDIENTE_TRANSACTION_BEGIN_FAILED";
            transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);
            operation = "read-sequence";
            technicalCode = "EXPEDIENTE_SEQUENCE_UNAVAILABLE";
            var sequenceQuery = new QueryOptions
            {
                TableName = "ra_consecutivo_expediente_archivo", DefaultAlias = alias,
                Columns = ["CONSECUTIVO_EXPEDIENTE AS Value"], Limit = 1,
                LockMode = QueryLockMode.ForUpdate
            };
            var sequenceResult = await _engine.GetAllBeginTransAsync<IntLookup>(sequenceQuery, connection, transaction, true);
            if (!sequenceResult.Success || sequenceResult.Data.FirstOrDefault() is not { } sequence)
                throw ResultFailure(operation, technicalCode, sequenceResult);
            var consecutive = checked(sequence.Value + 1);
            var year = DateTime.UtcNow.ToString("yy");
            var shortCode = $"{year}-{command.EmpresaId}-{command.UsuarioId}-{consecutive}";
            var uniqueCode = string.IsNullOrWhiteSpace(command.NombreExpediente)
                ? year + consecutive.ToString().PadLeft(8, '0')
                : command.NombreExpediente.Trim();

            var insert = InsertOptions("expediente_archivo", "ID_EXPEDIENTE", new()
            {
                ["CONSECUTIVO_EXPEDIENTE"] = 0, ["CODIGO_LARGO"] = shortCode,
                ["CODIGO_UNICO"] = uniqueCode, ["ID_USUARIO_GESTION"] = command.UsuarioId,
                ["FECHA_CREACION"] = DateTime.UtcNow.Date, ["FECHA_EXTREMA_INICIAL"] = command.FechaExtremaInicial.Date,
                ["FECHA_EXTREMA_FINAL"] = command.FechaExtremaFinal?.Date, ["TEMA_EXPEDIENTE"] = command.TemaExpediente,
                ["TIPO_EXPEDIENTE"] = command.IdTipoExpediente, ["MODULO_PRODUCTOR"] = "DOCUARCHI_API",
                ["ID_EMPRESA_EXPEDIENTE"] = command.EmpresaId, ["NUMERO_FOLIOS_CONTENIDOS"] = command.NumeroFolios,
                ["NOMBRE_AREA_TRD"] = command.Lookup.Area, ["CODIGO_AREA_TRD"] = command.IdArea,
                ["NOMBRE_SERIE_TRD"] = command.Lookup.Serie, ["CODIGO_SERIE_TRD"] = command.IdSerie,
                ["NOMBRE_SUBSERIE_TRD"] = command.Lookup.SubSerie, ["CODIGO_SUB_SERIE_TRD"] = command.IdSubSerie,
                ["OBSERVACION_EXPEDIENTE"] = command.ObservacionExpediente,
                ["NOMBRE_PERSONA_EXPEDIENTE"] = command.NombreSolicitante,
                ["IDENTIFICACION_PERSONA_EXPEDIENTE"] = command.IdentificacionSolicitante,
                ["ASUNTO_EXPEDIENTE"] = command.AsuntoExpediente, ["RA_TIP_EXPE_ID_TIPO_EXPEDIENTE"] = command.IdTipoExpediente,
                ["NUMERO_DIGITALIZADO_CONTENIDO"] = 0, ["NUMERO_ELECTRONICO_CONTENIDO"] = 0,
                ["TIPO_UNIDAD_ID_TIPO"] = command.IdUnidadConservacion,
                ["TIPO_UNIDAD_CONSERVACION"] = command.Lookup.UnidadConservacion,
                ["ID_TIPO_UNIDAD_DOCUMENTAL"] = command.IdTipoUnidadDocumental,
                ["NOMBRE_TIPO_UNIDAD_DOCUMENTAL"] = command.Lookup.TipoUnidadDocumental,
                ["ESTADO_ARCHIVO_EXPEDIENTE"] = 0, ["ID_FONDO"] = command.IdFondo,
                ["NOMBRE_FONDO"] = command.Lookup.Fondo, ["Id_tipos_ciclo_archivo"] = command.IdCiclo,
                ["NOMBRE_CICLO_ARCHIVO"] = command.Lookup.Ciclo, ["NOMBRE_RESPONSABLE_EXPEDIENTE"] = command.ResponsibleName,
                ["IDENFICACION_RESPONSABLE_EXPEDIENTE"] = command.ResponsibleIdentification,
                ["ALEAS_EXPEDIENTE"] = command.AliasExpediente, ["Estado_Publico_Sub_Expediente"] = 0,
                ["expediente_relacion_producion"] = 0, ["fecha_ret_central"] = command.FechaRetencionCentral,
                ["fecha_ret_gestion"] = command.FechaRetencionGestion, ["id_instrumento"] = command.IdInstrumento,
                ["fecha_registro"] = DateTime.UtcNow, ["GABINETE_PRODUCION"] = "PRODUCIONDOC",
                ["estado_expediente_electronico"] = 2, ["ID_DISCO"] = command.Lookup.Disco
            });
            operation = "insert-expediente";
            technicalCode = "EXPEDIENTE_INSERT_FAILED";
            var inserted = await _transactional.InsertLongBeginTransV2Async(insert, connection, transaction, cancellationToken);
            if (!inserted.Success || inserted.Data.FirstOrDefault() is not > 0)
                throw ResultFailure(operation, technicalCode, inserted);
            var result = new ExpedienteWriteResult(checked((int)inserted.Data.First()), consecutive,
                shortCode, uniqueCode, command.Lookup.Disco, command.Lookup.RutaBase);

            operation = "update-sequence";
            technicalCode = "EXPEDIENTE_SEQUENCE_UPDATE_FAILED";
            var sequenceUpdate = await _transactional.UpdateExactBeginTransV2Async(new QueryOptions
            {
                TableName = "ra_consecutivo_expediente_archivo",
                UpdateValues = new() { ["CONSECUTIVO_EXPEDIENTE"] = consecutive },
                Filters = new() { ["CONSECUTIVO_EXPEDIENTE"] = sequence.Value }
            }, connection, transaction, cancellationToken);
            if (!sequenceUpdate.Success || sequenceUpdate.Data.FirstOrDefault() != true)
                throw ResultFailure(operation, technicalCode, sequenceUpdate);

            var log = InsertOptions("ra_log_expediente", string.Empty, new()
            {
                ["desc_op"] = "CREA EXPEDIENTE", ["USER_OPER"] = command.Usuario,
                ["ID_USER"] = command.UsuarioId, ["DATE_TRANS"] = DateTime.UtcNow.Date,
                ["ID_UNIDAD"] = result.IdExpediente, ["IP_TRANS"] = command.Ip,
                ["HORA_REGISTRO"] = DateTime.UtcNow, ["MODULO_REGISTRO"] = "DOCUARCHI_API",
                ["CAMPOS"] = "CREACION EXPEDIENTE"
            });
            operation = "insert-audit";
            technicalCode = "EXPEDIENTE_LOG_FAILED";
            var logged = await _transactional.InsertExactBeginTransV2Async(log, connection, transaction, cancellationToken);
            if (!logged.Success || logged.Data.FirstOrDefault() <= 0)
                throw ResultFailure(operation, technicalCode, logged);

            operation = "initialize-xml";
            technicalCode = "EXPEDIENTE_XML_FAILED";
            xmlPath = await initializeXml(result, cancellationToken);
            operation = "commit";
            technicalCode = "EXPEDIENTE_COMMIT_FAILED";
            transaction.Commit();
            return result;
        }
        catch (Exception ex)
        {
            failure = ex as ExpedienteWriteException ?? new ExpedienteWriteException(operation, technicalCode, ex);
            if (transaction is not null)
                try { transaction.Rollback(); } catch (Exception rollback) { failure.RollbackFailure = rollback; }
            if (!string.IsNullOrWhiteSpace(xmlPath))
                try { await compensateXml(xmlPath, CancellationToken.None); }
                catch (Exception compensation) { failure.CompensationFailure = compensation; }
            if (ReferenceEquals(failure, ex)) throw;
            throw failure;
        }
        finally
        {
            // Attempt both releases, preserving the principal failure and its stack.
            var hadPrincipalFailure = failure is not null;
            try { transaction?.Dispose(); }
            catch (Exception cleanup)
            {
                if (failure is null) failure = new ExpedienteWriteException("release-resources", "EXPEDIENTE_RESOURCES_RELEASE_FAILED", cleanup);
                else failure.RecordCleanupFailure(cleanup);
            }
            try { connection?.Dispose(); }
            catch (Exception cleanup)
            {
                if (failure is null) failure = new ExpedienteWriteException("release-resources", "EXPEDIENTE_RESOURCES_RELEASE_FAILED", cleanup);
                else failure.RecordCleanupFailure(cleanup);
            }
            if (!hadPrincipalFailure && failure is not null) throw failure;
        }
    }

    public async Task<ExpedienteEditResult> UpdateAsync(ExpedienteEditCommand command, string alias,
        CancellationToken cancellationToken)
    {
        var codigoUnico = command.NombreExpediente == command.CodigoUnico
            ? command.CodigoUnico : command.NombreExpediente.Trim();
        if (codigoUnico.Length is 0 or > 70)
            throw new ArgumentException("EXPEDIENTE_EDIT_NAME_INVALID");

        using var connection = await _connections.GetOpenConnectionAsync(alias);
        using var transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            var options = new QueryOptions
            {
                TableName = "expediente_archivo",
                Filters = new()
                {
                    ["ID_EXPEDIENTE"] = command.IdExpediente,
                    ["fecha_registro"] = command.ExpectedVersion
                },
                UpdateValues = new()
                {
                    ["CODIGO_UNICO"] = codigoUnico,
                    ["FECHA_EXTREMA_INICIAL"] = command.FechaExtremaInicial.Date,
                    ["FECHA_EXTREMA_FINAL"] = command.FechaExtremaFinal?.Date,
                    ["NOMBRE_AREA_TRD"] = command.Lookup.Area,
                    ["CODIGO_AREA_TRD"] = command.IdArea,
                    ["NOMBRE_SERIE_TRD"] = command.Lookup.Serie,
                    ["CODIGO_SERIE_TRD"] = command.IdSerie,
                    ["NOMBRE_SUBSERIE_TRD"] = command.Lookup.SubSerie,
                    ["CODIGO_SUB_SERIE_TRD"] = command.IdSubSerie,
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
            };
            if (command.Descriptions is { } descriptions)
            {
                options.UpdateValues["TEMA_EXPEDIENTE"] = descriptions.TemaExpediente;
                options.UpdateValues["ASUNTO_EXPEDIENTE"] = descriptions.AsuntoExpediente;
                options.UpdateValues["OBSERVACION_EXPEDIENTE"] = descriptions.ObservacionExpediente;
                options.UpdateValues["NOMBRE_PERSONA_EXPEDIENTE"] = descriptions.NombreSolicitante;
                options.UpdateValues["IDENTIFICACION_PERSONA_EXPEDIENTE"] = descriptions.IdentificacionSolicitante;
            }
            var update = await _transactional.UpdateExactBeginTransV2Async(options, connection, transaction, cancellationToken);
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
        QueryResult<T> result;
        try
        {
            result = await _engine.GetAllAsync<T>(new QueryOptions
        {
            TableName = table, DefaultAlias = alias, Filters = filters,
            Columns = columns, Limit = 1
        });
        }
        catch (Exception ex)
        {
            throw new ExpedienteWriteException("resolve-lookup", "EXPEDIENTE_LOOKUP_FAILED", ex);
        }
        if (!result.Success) throw ResultFailure("resolve-lookup", "EXPEDIENTE_LOOKUP_FAILED", result);
        return result.Data.FirstOrDefault();
    }

    private static ExpedienteWriteException ResultFailure<T>(string operation, string code, QueryResult<T> result) =>
        new(operation, code, result.Cause ?? (string.IsNullOrWhiteSpace(result.ErrorMessage) ? null
            : new InvalidOperationException(result.ErrorMessage)));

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
    private sealed class OrganizationIdRow { public int IdOrganigrama { get; init; } }
    private sealed class InstrumentLookup { public int Id { get; init; } public int Type { get; init; } }
    private sealed class PersonLookup { public string? Name { get; init; } public string? Identification { get; init; } }
    private sealed class RouteLookup { public int Disk { get; init; } public string? Path { get; init; } }
    private sealed class IntLookup { public int Value { get; init; } }
    private sealed class ExpedienteEditRow
    {
        public int IdExpediente { get; init; }
        public string? CodigoUnico { get; init; }
        public string? TemaExpediente { get; init; }
        public string? AsuntoExpediente { get; init; }
        public string? ObservacionExpediente { get; init; }
        public string? NombreSolicitante { get; init; }
        public string? IdentificacionSolicitante { get; init; }
        public int PaginasDigitalizadas { get; init; }
        public int DocumentosElectronicos { get; init; }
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
