using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using MiApp.DTOs.DTOs.Workflow.RutaTrabajo;
using MiApp.DTOs.DTOs.Radicacion.Tramite;

namespace MiApp.Repository.Repositorio.Workflow.RutaTrabajo;

public sealed partial class RegistroRadicadoTareaWorkflowRepository
{
    /// <summary>Serializa por ruta y recupera la tarea del mismo radicado solo si su identidad inicial coincide con el traspaso.</summary>
    /// <param name="conexion">Conexión de la transacción Workflow.</param>
    /// <param name="transaccion">Transacción que mantendrá el bloqueo hasta crear o recuperar.</param>
    /// <param name="idRuta">Ruta canónica preparada.</param>
    /// <param name="nombreRuta">Sufijo validado de la tabla dinámica.</param>
    /// <param name="idGabinete">Gabinete esperado del trámite.</param>
    /// <param name="idUsuario">Propietario inicial validado.</param>
    /// <param name="idActividad">Actividad inicial validada.</param>
    /// <param name="idFlujo">Flujo backend o cero cuando es ruta.</param>
    /// <param name="idNodo">Nodo registrado del flujo o cero.</param>
    /// <param name="idUsuarioFlujo">Usuario específico de flujo preparado por backend.</param>
    /// <param name="relaciones">Mapeo canónico que contiene el consecutivo definitivo.</param>
    /// <param name="tareaEsperada">Vínculo previo de respuesta, o cero cuando aún no hay.</param>
    /// <returns>Tarea existente compatible o cero; duplicidad/cruce falla sin crear otra tarea.</returns>
    private static async Task<long> BloquearRutaYRecuperarTareaDelRadicadoAsync(
        IDbConnection conexion, IDbTransaction transaccion, int idRuta, string nombreRuta,
        int idGabinete, int idUsuario, int idActividad, int idFlujo, int idNodo, int idUsuarioFlujo,
        IReadOnlyCollection<RelacionCamposRutaWorklflowDto> relaciones, long tareaEsperada)
    {
        var rutas = (await conexion.QueryAsync<int>("SELECT id_Ruta FROM rutas_workflow WHERE id_Ruta=@idRuta AND Nombre_Ruta=@nombreRuta FOR UPDATE",
            new { idRuta, nombreRuta }, transaccion)).AsList();
        if (rutas.Count != 1) throw new InvalidOperationException("No se pudo reservar una ruta Workflow única.");
        var consecutivos = relaciones.Where(r => string.Equals(r.NombreCampoPlantilla?.Trim(), "Consecutivo_Rad", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (consecutivos.Length != 1 || !Regex.IsMatch(consecutivos[0].NombreCampoRuta ?? "", "^[A-Za-z_][A-Za-z0-9_]{0,99}$")
            || string.IsNullOrWhiteSpace(consecutivos[0].DatoCampoPlantilla))
            throw new InvalidOperationException("El traspaso requiere un mapeo único del consecutivo definitivo.");
        var columna = consecutivos[0].NombreCampoRuta;
        var radicado = consecutivos[0].DatoCampoPlantilla;
        var tareas = (await conexion.QueryAsync<IdentidadInicialTareaTraspaso>($"""
            SELECT d.INICIO_TAREAS_WORKFLOW_ID_TAREA IdTarea,d.ID_GABINETE Gabinete,d.FLUJO_TRABAJO_WF Flujo,
              e.Id_Usuario Usuario,e.Id_Actividad Actividad,e.ID_FLUJO_TRABAJO FlujoEstado,
              e.ID_ACTIVIDAD_FLUJO_TRABAJO Nodo,e.ID_USUARIO_WORKFLOW_FLUJO_TRABAJO UsuarioFlujo,
              e.ESTADO_ACTIVIDA_MODULO_RAD Marcador
            FROM `DAT_ADIC_TAR{nombreRuta}` d
            JOIN inicio_tareas_workflow i ON i.id_Tarea=d.INICIO_TAREAS_WORKFLOW_ID_TAREA AND i.Rutas_Workflow_id_Ruta=@idRuta
            LEFT JOIN estados_tarea_workflow e ON e.Inicio_Tareas_Workflow_id_Tarea=i.id_Tarea
              AND e.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta=@idRuta
              AND e.id_Estado=(SELECT MIN(e0.id_Estado) FROM estados_tarea_workflow e0 WHERE e0.Inicio_Tareas_Workflow_id_Tarea=i.id_Tarea)
            WHERE d.`{columna}`=@radicado LIMIT 2
            """, new { idRuta, radicado }, transaccion)).AsList();
        if (tareas.Count > 1) throw new InvalidOperationException("El radicado tiene varias tareas Workflow.");
        if (tareas.Count == 0)
        {
            if (tareaEsperada > 0) throw new InvalidOperationException("El vínculo previo de respuesta no coincide con la ruta.");
            return 0;
        }
        var tarea = tareas[0];
        if (tarea.IdTarea <= 0 || tarea.Gabinete != idGabinete || tarea.Usuario != idUsuario || tarea.Actividad != idActividad
            || tarea.Flujo != idFlujo || tarea.FlujoEstado != idFlujo || tarea.Nodo != idNodo || tarea.UsuarioFlujo != idUsuarioFlujo
            || tarea.Marcador != 0 || tareaEsperada > 0 && tarea.IdTarea != tareaEsperada)
            throw new InvalidOperationException("La tarea existente no conserva la identidad inicial del traspaso.");
        return tarea.IdTarea;
    }

    private sealed class IdentidadInicialTareaTraspaso
    {
        public long IdTarea { get; set; }
        public int Gabinete { get; set; }
        public int Flujo { get; set; }
        public int? Usuario { get; set; }
        public int? Actividad { get; set; }
        public int? FlujoEstado { get; set; }
        public int? Nodo { get; set; }
        public int? UsuarioFlujo { get; set; }
        public int? Marcador { get; set; }
    }
}
