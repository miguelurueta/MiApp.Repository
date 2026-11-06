using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.DTOs.DTOs.Workflow.RutaTrabajo;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado;

public interface ITraspasoAutomaticoWorkflowRadicacion
{
    /// <summary>Confirma el traspaso de modalidad1 por identidad documental, sin crear un estado de gestión en Radicación.</summary>
    /// <param name="aliasDa">Alias DA autenticado de la radicación.</param>
    /// <param name="idPlantilla">Plantilla que contiene el documento.</param>
    /// <param name="idRadicado">Identidad persistida en la tabla de plantilla.</param>
    /// <param name="idTipoTramite">Trámite backend que debe conservar modalidad1.</param>
    /// <param name="nombrePlantilla">Tabla backend validada, contrastada con el registro general.</param>
    /// <param name="radicado">Consecutivo definitivo del documento.</param>
    /// <param name="idRadicador">Propietario radicador del alta, distinto del usuario Workflow.</param>
    /// <param name="idRuta">Ruta backend de la tarea preparada.</param>
    /// <param name="prepararTarea">Creación o recuperación Workflow; recibe el vínculo existente de respuesta o cero.</param>
    /// <param name="diagnostico">Causa principal, commit DA y fallos secundarios internos.</param>
    /// <returns>Tarea confirmada o fallo interno controlado; DA y WF mantienen transacciones separadas.</returns>
    Task<AppResponses<RegistroTareaWorkflowResultDto>> ConfirmarTraspasoAutomaticoWorkflowAsync(
        string aliasDa, int idPlantilla, int idRadicado, int idTipoTramite, string nombrePlantilla,
        string radicado, int idRadicador, int idRuta,
        Func<long, Task<AppResponses<RegistroTareaWorkflowResultDto>>> prepararTarea, DatabaseOperationDiagnostics diagnostico);
}

public partial class RaRadEstadosModuloRadicacionR : ITraspasoAutomaticoWorkflowRadicacion
{
    /// <summary>Bloquea el documento ya registrado, coordina la tarea idempotente y confirma respuesta y marcador sin escribir estados DA.</summary>
    /// <param name="aliasDa">Alias DA autenticado de la radicación.</param>
    /// <param name="idPlantilla">Plantilla del documento que se confirma.</param>
    /// <param name="idRadicado">Identidad del documento persistido.</param>
    /// <param name="idTipoTramite">Trámite backend esperado en la plantilla.</param>
    /// <param name="nombrePlantilla">Nombre de tabla obtenido de configuración backend.</param>
    /// <param name="radicado">Consecutivo definitivo, usado siempre como parámetro SQL.</param>
    /// <param name="idRadicador">Radicador original que debe conservar el documento.</param>
    /// <param name="idRuta">Ruta preparada por las validaciones Workflow.</param>
    /// <param name="prepararTarea">Operación idempotente que crea o recupera la tarea única del documento.</param>
    /// <param name="diagnostico">Causa interna y estado de la confirmación DA, no serializados directamente.</param>
    /// <returns>Identidad Workflow confirmada; un fallo conserva el documento y no simula rollback entre bases.</returns>
    public async Task<AppResponses<RegistroTareaWorkflowResultDto>> ConfirmarTraspasoAutomaticoWorkflowAsync(
        string aliasDa, int idPlantilla, int idRadicado, int idTipoTramite, string nombrePlantilla,
        string radicado, int idRadicador, int idRuta,
        Func<long, Task<AppResponses<RegistroTareaWorkflowResultDto>>> prepararTarea, DatabaseOperationDiagnostics diagnostico)
    {
        IDbConnection? conexion = null;
        IDbTransaction? transaccion = null;
        var etapa = "validar-traspaso";
        try
        {
            if (_dbConnectionFactory == null || string.IsNullOrWhiteSpace(aliasDa) || idPlantilla <= 0 || idRadicado <= 0
                || idTipoTramite <= 0 || idRadicador <= 0 || idRuta <= 0 || string.IsNullOrWhiteSpace(radicado)
                || !Regex.IsMatch(nombrePlantilla ?? "", "^[A-Za-z_][A-Za-z0-9_]{0,99}$"))
                throw new InvalidOperationException("Contexto de traspaso backend incompleto.");
            conexion = await _dbConnectionFactory.GetOpenConnectionAsync(aliasDa);
            transaccion = conexion.BeginTransaction(IsolationLevel.ReadCommitted);
            etapa = "bloquear-registro-general";
            var identidades = (await conexion.QueryAsync<IdentidadGeneralTraspaso>("""
                SELECT id_registro_general_radicado Id,Nombre_plantilla_radicado Nombre
                FROM ra_registro_general_radicacion
                WHERE System_Plantilla_Radicado_id_Plantilla=@idPlantilla AND id_Radicado_plantilla=@idRadicado
                  AND Consecutivo_Rad=@radicado LIMIT 2 FOR UPDATE
                """, new { idPlantilla, idRadicado, radicado }, transaccion)).AsList();
            if (identidades.Count != 1 || !string.Equals(identidades[0].Nombre, nombrePlantilla, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La identidad documental del traspaso no es única.");
            etapa = "validar-documento-modalidad";
            var documentos = (await conexion.QueryAsync<DocumentoModalidadTraspaso>($"""
                SELECT p.Flag_Flow Marcador,t.requiere_respuesta RequiereRespuesta
                FROM `{nombrePlantilla}` p JOIN tipo_doc_entrante t
                  ON t.id_Tipo_Doc_Entrante=p.tipo_doc_entrante_id_tipo_doc_entrante
                  AND t.system_plantilla_radicado_id_plantilla=p.System_Plantilla_Radicado_id_Plantilla
                WHERE p.id_Radicado=@idRadicado AND p.Consecutivo_Rad=@radicado
                  AND p.System_Plantilla_Radicado_id_Plantilla=@idPlantilla
                  AND p.Usuario_Radicador_id_usuario=@idRadicador
                  AND t.id_Tipo_Doc_Entrante=@idTipoTramite AND t.util_tipo_modulo_envio=1
                  AND t.estado_tipo_documento=1 AND t.tipo_tramite=1 LIMIT 2 FOR UPDATE
                """, new { idPlantilla, idRadicado, idRadicador, idTipoTramite, radicado }, transaccion)).AsList();
            if (documentos.Count != 1 || documentos[0].Marcador is not (4 or 1) || documentos[0].RequiereRespuesta is not (0 or 1))
                throw new InvalidOperationException("El documento no admite confirmar el traspaso Workflow.");
            var estadosDa = await conexion.ExecuteScalarAsync<int>("""
                SELECT COUNT(*) FROM ra_rad_estados_modulo_radicacion
                WHERE system_plantilla_radicado_id_Plantilla=@idPlantilla AND id_radicado=@idRadicado
                """, new { idPlantilla, idRadicado }, transaccion);
            if (estadosDa != 0) throw new InvalidOperationException("La modalidad Workflow tiene un estado DA incompatible.");
            etapa = "validar-respuesta-traspaso";
            var respuestas = (await conexion.QueryAsync<RespuestaTraspaso>("""
                SELECT ID_RESPUESTA_RADICADO Id,ID_TAREA_WF Tarea,ID_RUTA_WF Ruta
                FROM ra_respuesta_radicado WHERE RADICADO=@radicado LIMIT 2 FOR UPDATE
                """, new { radicado }, transaccion)).AsList();
            if (respuestas.Count > 1 || respuestas.Count == 0 && documentos[0].RequiereRespuesta == 1
                || respuestas.Count == 1 && respuestas[0].Ruta > 0 && respuestas[0].Ruta != idRuta)
                throw new InvalidOperationException("La solicitud de respuesta no permite confirmar el traspaso.");
            etapa = "preparar-tarea-traspaso";
            var tarea = await prepararTarea(respuestas.Count == 1 ? respuestas[0].Tarea.GetValueOrDefault() : 0);
            if (!tarea.success || tarea.data?.idTareaWorkflow is not > 0)
            {
                diagnostico.Capture(etapa, null);
                transaccion.Rollback();
                return new() { success = false, data = null!, message = "No se pudo confirmar el traspaso Workflow.", errors = [] };
            }
            etapa = "confirmar-vinculos-traspaso";
            if (respuestas.Count == 1)
            {
                var respuesta = respuestas[0];
                if (respuesta.Tarea > 0 && respuesta.Tarea != tarea.data.idTareaWorkflow)
                    throw new InvalidOperationException("La respuesta ya pertenece a otra tarea Workflow.");
                await conexion.ExecuteAsync("UPDATE ra_respuesta_radicado SET ID_TAREA_WF=@Tarea,ID_RUTA_WF=@idRuta WHERE ID_RESPUESTA_RADICADO=@Id",
                    new { Tarea = tarea.data.idTareaWorkflow, idRuta, respuesta.Id }, transaccion);
            }
            await conexion.ExecuteAsync($"UPDATE `{nombrePlantilla}` SET Flag_Flow=1 WHERE id_Radicado=@idRadicado AND Consecutivo_Rad=@radicado AND Flag_Flow IN (4,1)",
                new { idRadicado, radicado }, transaccion);
            etapa = "commit-traspaso-da";
            diagnostico.AttemptCommit();
            transaccion.Commit();
            diagnostico.ConfirmCommit();
            return tarea;
        }
        catch (Exception causa)
        {
            diagnostico.Capture(etapa, causa);
            try { transaccion?.Rollback(); }
            catch (Exception secundaria) { diagnostico.CaptureSecondary("rollback-traspaso-da", secundaria); }
            return new() { success = false, data = null!, message = "No se pudo confirmar el traspaso Workflow.", errors = [] };
        }
        finally
        {
            try { transaccion?.Dispose(); }
            catch (Exception secundaria) { diagnostico.CaptureSecondary("dispose-traspaso-da", secundaria); }
            try { conexion?.Dispose(); }
            catch (Exception secundaria) { diagnostico.CaptureSecondary("dispose-conexion-traspaso", secundaria); }
        }
    }

    private sealed class IdentidadGeneralTraspaso { public long Id { get; set; } public string Nombre { get; set; } = ""; }
    private sealed class DocumentoModalidadTraspaso { public int Marcador { get; set; } public int? RequiereRespuesta { get; set; } }
    private sealed class RespuestaTraspaso { public long Id { get; set; } public long? Tarea { get; set; } public int? Ruta { get; set; } }
}
