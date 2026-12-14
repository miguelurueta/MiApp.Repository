namespace MiApp.Repository.Repositorio.Account.Preferencias.Sidebar;

/// <summary>Conserva el fallo o conteo inesperado de un resultado del motor, sin copiar sus textos ni SQL.</summary>
public sealed class FalloResultadoSidebarException : Exception
{
    public int CodigoResultado { get; }
    public int? FilasAfectadas { get; }

    /// <summary>Conserva código, conteo y causa del proveedor únicamente para diagnóstico interno.</summary>
    /// <param name="codigoResultado">Código numérico que entregó el motor; cero puede acompañar un conteo inválido.</param>
    /// <param name="filasAfectadas">Conteo conocido o null cuando no estuvo disponible.</param>
    /// <param name="causa">Causa original disponible; no se publica su mensaje.</param>
    public FalloResultadoSidebarException(int codigoResultado, int? filasAfectadas, Exception? causa)
        : base("El motor no acreditó el resultado requerido para la preferencia.", causa)
    {
        CodigoResultado = codigoResultado; FilasAfectadas = filasAfectadas;
    }
}
