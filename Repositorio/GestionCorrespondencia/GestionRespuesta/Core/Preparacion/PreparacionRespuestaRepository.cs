using System.Text.RegularExpressions;
using MiApp.Models.Models.GestionCorrespondencia.GestionRespuesta.Core.Preparacion;
using MiApp.Repository.DataAccess;
using MiApp.Models.Models.GestorDocumental.Editor;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.Core.Preparacion;

public interface IPreparacionRespuestaRepository
{
    /// <summary>Consulta el contexto operativo proyectando responsable y propietario desde el destinatario vigente.</summary>
    /// <param name="respuestaId">Identificador de la respuesta cuyo contexto se consulta.</param>
    /// <param name="alias">Alias Gestión resuelto por el servidor.</param>
    /// <param name="ct">Cancelación de la lectura sin efectos.</param>
    /// <returns>Contexto con IdResponsable e IdPropietario derivados de ID_REMIT_DEST_INT, o null si no existe.</returns>
    Task<ContextoPreparacionRow?> Contexto(long respuestaId, string alias, CancellationToken ct);
    Task<IdentidadPreparacionRow?> Identidad(int usuarioId, string alias, CancellationToken ct);
    Task<PoliticaPreparacionRow?> Politica(ContextoPreparacionRow contexto, int empresaId, string alias, CancellationToken ct);
    Task<IReadOnlyList<SolicitudPreparacionRow>> Solicitudes(long respuestaId, string alias, CancellationToken ct);
    Task<long?> UltimoFirmante(long respuestaId, string alias, CancellationToken ct);
    Task<IReadOnlyList<RaEditorDocument>> Documentos(long respuestaId, string alias, CancellationToken ct);
}

public sealed class PreparacionRespuestaRepository(IDapperCrudEngine crud) : IPreparacionRespuestaRepository
{
    /// <summary>Consulta el contexto operativo proyectando responsable y propietario desde el destinatario vigente.</summary>
    /// <param name="respuestaId">Identificador de la respuesta cuyo contexto se consulta.</param>
    /// <param name="alias">Alias Gestión resuelto por el servidor.</param>
    /// <param name="ct">Cancelación de la lectura sin efectos.</param>
    /// <returns>Contexto con IdResponsable e IdPropietario derivados de ID_REMIT_DEST_INT, o null si no existe.</returns>
    public async Task<ContextoPreparacionRow?> Contexto(long respuestaId, string alias, CancellationToken ct)
        => (await Read<ContextoPreparacionRow>(new QueryOptions
        {
            TableName = "ra_respuesta_radicado", DefaultAlias = alias,
            Columns = ["ID_RESPUESTA_RADICADO AS IdRespuesta", "ID_TAREA_WF AS IdTarea", "ID_RUTA_WF AS IdRuta",
                "ID_REMIT_DEST_INT AS IdResponsable", "ID_REMIT_DEST_INT AS IdPropietario", "ID_AREA AS IdArea",
                "system_plantilla_radicado_id_plantilla AS IdPlantilla", "codigo_dest_externo AS IdDestinatario",
                "RADICADO AS Radicado", "DESTINATARIO AS Destinatario", "FECHA_VENCE AS FechaVence",
                "ID_IMAGEN_RESPUESTA AS IdDocumento", "UPDATED_AT AS Actualizado"],
            Filters = new() { ["ID_RESPUESTA_RADICADO"] = respuestaId }, Limit = 2
        }, LecturaPreparacion.Contexto, ct)).SingleOrDefault();

    public async Task<IdentidadPreparacionRow?> Identidad(int usuarioId, string alias, CancellationToken ct)
        => (await Read<IdentidadPreparacionRow>(new QueryOptions
        {
            TableName = "remit_dest_interno", DefaultAlias = alias,
            Columns = ["id_Remit_Dest_Int AS Id", "Areas_Dep_Radicacion_id_Areas_Dep AS IdArea",
                "Empresa_Gestion_Documental_id_empresa AS IdEmpresa", "Nombre_Remitente AS Nombre", "Cargo_Remite AS Cargo"],
            Filters = new() { ["id_Remit_Dest_Int"] = usuarioId, ["Estado_Usuario"] = 1,
                ["estado_usuario_para_gestion_respuesta"] = 1 }, Limit = 2
        }, LecturaPreparacion.Identidad, ct)).SingleOrDefault();

    public async Task<PoliticaPreparacionRow?> Politica(ContextoPreparacionRow contexto, int empresaId, string alias, CancellationToken ct)
    {
        if (contexto.IdPlantilla is not > 0 || string.IsNullOrWhiteSpace(contexto.Radicado)) return null;
        var plantilla = (await Read<PlantillaPreparacionRow>(new QueryOptions
        {
            TableName = "system_plantilla_radicado", DefaultAlias = alias,
            Columns = ["Nombre_Plantilla_Radicado AS Nombre", "EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA AS IdEmpresa"],
            Filters = new() { ["id_Plantilla"] = contexto.IdPlantilla.Value, ["Estado_Plantilla"] = 1 }, Limit = 2
        }, LecturaPreparacion.Plantilla, ct)).SingleOrDefault();
        // Nombre obtenido del catálogo del servidor. Nunca se acepta un identificador del cliente.
        if (plantilla is not null && plantilla.IdEmpresa != empresaId) throw new UnauthorizedAccessException();
        if (plantilla is null || !Regex.IsMatch(plantilla.Nombre, "^[A-Za-z][A-Za-z0-9_]{0,63}$")) return null;
        var tramite = (await Read<TramitePreparacionRow>(new QueryOptions
        {
            TableName = plantilla.Nombre, DefaultAlias = alias,
            Columns = ["tipo_doc_entrante_id_tipo_doc_entrante AS IdTipoDocumento"],
            Filters = new() { ["Consecutivo_Rad"] = contexto.Radicado }, Limit = 2
        }, LecturaPreparacion.Tramite, ct)).SingleOrDefault();
        if (tramite is null) return null;
        return (await Read<PoliticaPreparacionRow>(new QueryOptions
        {
            TableName = "tipo_doc_entrante", DefaultAlias = alias,
            Columns = ["resp_correo_fisico_electronico AS Canal", "util_firma_digital_protocolo_respuesta AS FirmaDigital",
                "util_envio_correo_certificado AS CorreoCertificado"],
            Filters = new() { ["id_Tipo_Doc_Entrante"] = tramite.IdTipoDocumento,
                ["system_plantilla_radicado_id_plantilla"] = contexto.IdPlantilla.Value, ["estado_tipo_documento"] = 1 }, Limit = 2
        }, LecturaPreparacion.Politica, ct)).SingleOrDefault();
    }

    public async Task<IReadOnlyList<SolicitudPreparacionRow>> Solicitudes(long respuestaId, string alias, CancellationToken ct)
        => await Read<SolicitudPreparacionRow>(new QueryOptions
        {
            TableName = "ra_cd_solicitudes_aprobacion", DefaultAlias = alias,
            Columns = ["ID_SOLICITUDES_APROBACION AS Id", "ESTADO_APROBACION AS Estado",
                "FECHA_REGISTRO_SOLICITUD AS FechaSolicitud", "FECHA_REGISTRO_APROBACION AS FechaDecision"],
            Filters = new() { ["Ra_Respuesta_Radicado_ID_RESPUESTA_RADICADO"] = respuestaId },
            OrderByFields = [new() { Column = "ID_SOLICITUDES_APROBACION", Direction = "ASC" }], Limit = 501
        }, LecturaPreparacion.Aprobacion, ct);

    public async Task<long?> UltimoFirmante(long respuestaId, string alias, CancellationToken ct)
        => (await Read<UltimoFirmantePreparacionRow>(new QueryOptions
        {
            TableName = "ra_ra_registro_down_formato", DefaultAlias = alias, Columns = ["id_usuario_firma AS Id"],
            Filters = new() { ["ra_respuesta_radicado_ID_RESPUESTA_RADICADO"] = respuestaId },
            OrderByFields = [new() { Column = "id_registro_dow", Direction = "DESC" }], Limit = 1
        }, LecturaPreparacion.Firmas, ct)).SingleOrDefault()?.Id;

    private async Task<IReadOnlyList<T>> Read<T>(QueryOptions options, LecturaPreparacion operation, CancellationToken ct) where T : class
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            var result = await crud.GetAllAsync<T>(options);
            ct.ThrowIfCancellationRequested();
            if (!result.Success || result.Data is null) throw new LecturaPreparacionException(operation, result.Cause);
            var rows = result.Data.ToArray();
            // No usar un conjunto truncado de solicitudes como evidencia de ausencia de pendientes.
            if (rows.Length >= 501) throw new LecturaPreparacionException(operation);
            return rows;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (LecturaPreparacionException) { throw; }
        catch (Exception ex) { throw new LecturaPreparacionException(operation, ex); }
    }

    public Task<IReadOnlyList<RaEditorDocument>> Documentos(long respuestaId, string alias, CancellationToken ct)
        => Read<RaEditorDocument>(new QueryOptions
        {
            TableName = "ra_editor_documents", DefaultAlias = alias,
            Columns = ["ra_editor_documents.document_id AS DocumentId", "ra_editor_documents.document_html AS DocumentHtml",
                "ra_editor_documents.updated_at AS UpdatedAt", "ra_editor_documents.template_id AS TemplateId",
                "ra_editor_documents.template_version AS TemplateVersion", "ra_editor_documents.status_code AS StatusCode"],
            Joins = ["INNER JOIN ra_editor_document_context ON ra_editor_document_context.document_id = ra_editor_documents.document_id",
                "INNER JOIN ra_editor_context_definitions ON ra_editor_context_definitions.context_definition_id = ra_editor_document_context.context_definition_id"],
            RawConditions = ["WHERE ra_editor_document_context.entity_id = @respuestaId AND ra_editor_document_context.is_active = @activo AND ra_editor_context_definitions.is_active = @activo AND ra_editor_context_definitions.context_code = @contexto"],
            RawParameters = new() { ["respuestaId"] = respuestaId, ["activo"] = 1, ["contexto"] = "RAD_GESTION_RESPUESTA" },
            Limit = 2
        }, LecturaPreparacion.Version, ct);
}
