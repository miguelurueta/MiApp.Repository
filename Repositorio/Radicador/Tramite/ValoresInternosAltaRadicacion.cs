using MiApp.DTOs.DTOs.Radicacion.Tramite;

namespace MiApp.Repository.Repositorio.Radicador.Tramite;

/// <summary>Lee los valores internos que la orquestación y el repositorio fijan en los parámetros backend existentes.</summary>
internal static class ValoresInternosAltaRadicacion
{
    /// <summary>Obtiene el instante local capturado para el alta; los builders aislados conservan el respaldo local existente.</summary>
    /// <param name="parametros">Parámetros resueltos por el servidor, independientes del payload público.</param>
    /// <returns>Fecha operativa tipada que deben compartir las filas de la misma alta.</returns>
    internal static DateTime ObtenerFechaOperativa(ParametrosRadicadosDto parametros)
        => parametros.TipoDocEntrante.ExtraParametros.TryGetValue("FechaOperativaRadicacion", out var fecha) && fecha is DateTime valor
            ? valor : DateTime.Now;

    /// <summary>Resuelve el marcador inicial de plantilla según la modalidad canónica backend.</summary>
    /// <param name="parametros">Trámite backend con modalidad fijada por el repositorio y flow_tipo configurado.</param>
    /// <returns>Cuatro mientras modalidad1 confirma su traspaso; siete para soporte3; dos antes del vínculo de2 y en el respaldo histórico; flow_tipo en otras modalidades.</returns>
    internal static int ObtenerMarcadorInicialPlantilla(ParametrosRadicadosDto parametros)
    {
        if (parametros.TipoDocEntrante.ExtraParametros.TryGetValue("TipoModuloEnvioBackend", out var modalidad) && modalidad is 1) return 4;
        if (parametros.TipoDocEntrante.ExtraParametros.TryGetValue("TipoModuloEnvioBackend", out var moduloBackend)
            && moduloBackend is 3)
            return 7;
        return parametros.TipoDocEntrante.ExtraParametros.TryGetValue("TipoModuloEnvioCanonico", out var modulo) && modulo is 2 or 3
            ? 2 : parametros.TipoDocEntrante.FlowTipo;
    }
}
