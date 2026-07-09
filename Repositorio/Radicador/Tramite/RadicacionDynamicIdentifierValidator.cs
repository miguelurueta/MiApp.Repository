using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    /// <summary>
    /// Valida identificadores legacy usados como tabla/columna dinamica de radicacion.
    /// </summary>
    public static class RadicacionDynamicIdentifierValidator
    {
        private static readonly Regex SafeIdentifierPattern = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);

        public static string Resolve(string identifier, string fieldName)
        {
            if (string.IsNullOrWhiteSpace(identifier))
            {
                throw new InvalidOperationException($"{fieldName} requerido");
            }

            var trimmed = identifier.Trim();
            if (!SafeIdentifierPattern.IsMatch(trimmed))
            {
                throw new InvalidOperationException($"{fieldName} invalido");
            }

            return trimmed;
        }
    }
}
