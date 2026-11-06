using System.Data;
using Dapper;

namespace MiApp.Repository.Repositorio.Radicador.Tramite;

/// <summary>Coordina las escrituras que crean un activo DA mediante la fila InnoDB estable de la plantilla.</summary>
internal static class ExclusionActivoRadicacion
{
    /// <summary>Bloquea la plantilla hasta finalizar la transacción y consulta el activo del radicador con una lectura actual.</summary>
    /// <param name="conexion">Conexión DA abierta de la operación que va a insertar o activar el estado.</param>
    /// <param name="transaccion">Transacción que conserva el bloqueo hasta confirmar o revertir la escritura.</param>
    /// <param name="idPlantilla">Plantilla persistida que proporciona la fila estable de exclusión.</param>
    /// <param name="idRadicador">Radicador relacionado con el actor autenticado; no es el usuario Gestión.</param>
    /// <param name="idEstadoExcluido">Estado que se está tomando y se excluye de la búsqueda de otro activo.</param>
    /// <returns>Indica si ya existe otro activo dentro del contexto protegido.</returns>
    /// <exception cref="InvalidOperationException">La plantilla no existe y no es posible garantizar exclusión.</exception>
    internal static async Task<bool> BloquearPlantillaYConsultarActivoAsync(
        IDbConnection conexion, IDbTransaction transaccion, int idPlantilla, int idRadicador, long idEstadoExcluido = 0)
    {
        var plantilla = await conexion.QuerySingleOrDefaultAsync<int?>(
            "SELECT id_Plantilla FROM system_plantilla_radicado WHERE id_Plantilla = @idPlantilla FOR UPDATE",
            new { idPlantilla }, transaccion).ConfigureAwait(false);
        if (plantilla != idPlantilla)
            throw new InvalidOperationException("No existe la plantilla requerida para coordinar el estado activo.");

        var activo = await conexion.QueryFirstOrDefaultAsync<long?>("""
            SELECT id_estado_radicado FROM ra_rad_estados_modulo_radicacion
            WHERE system_plantilla_radicado_id_Plantilla = @idPlantilla
              AND id_usuario_radicado = @idRadicador AND estado = 0
              AND id_estado_radicado <> @idEstadoExcluido
            LIMIT 1 FOR UPDATE
            """, new { idPlantilla, idRadicador, idEstadoExcluido }, transaccion).ConfigureAwait(false);
        return activo.HasValue;
    }
}
