using System.Data.Common;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.Radicador;

/// <summary>Clasifica causas de consultas de radicación mediante códigos numéricos seguros, sin convertir excepciones a texto.</summary>
internal static class DiagnosticoConsultasRadicacion
{
    /// <summary>Obtiene el código disponible del proveedor y conserva explícitamente la ausencia de causa técnica conocida.</summary>
    /// <param name="causa">Cadena interna disponible; nunca se serializa ni se convierte a mensaje público.</param>
    /// <param name="codigoResultado">Código numérico disponible en el resultado fallido.</param>
    /// <param name="codigoSinCausa">Código controlado del caso sin causa técnica conocida en la operación.</param>
    /// <returns>Código numérico observado, timeout o el código controlado de causa no disponible.</returns>
    internal static string ObtenerCodigoTecnicoProveedor(Exception? causa, int codigoResultado, string codigoSinCausa)
    {
        for (var nivel = 0; causa is not null && nivel < 8; nivel++, causa = causa.InnerException)
        {
            if (causa is MySqlException mysql) return "MYSQL_" + mysql.Number;
            if (causa is TimeoutException) return codigoSinCausa.StartsWith("TRAMITE_", StringComparison.Ordinal)
                ? "TRAMITE_CONSULTA_TIMEOUT" : "PLANTILLA_CONSULTA_TIMEOUT";
            if (causa is DbException proveedor) return "DB_" + proveedor.ErrorCode;
        }
        return codigoResultado != 0 ? "RESULTADO_" + codigoResultado : codigoSinCausa;
    }
}
