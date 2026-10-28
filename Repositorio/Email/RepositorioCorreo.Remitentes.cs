using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Email;

namespace MiApp.Repository.Repositorio.Email;

public sealed partial class RepositorioCorreo
{
    /// <summary>Devuelve hasta dos remitentes activos para detectar seleccion ambigua.</summary>
    public async Task<AppResponses<List<RaEmailConfiguracionEmpresa>>> ObtenerRemitentesEmpresaAsync(
        int idEmpresa, string? fromEmail, string defaultDbAlias, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (idEmpresa <= 0)
            return Failure<List<RaEmailConfiguracionEmpresa>>("EMAIL_EMPRESA_REQUIRED", "El contexto de empresa es obligatorio.");
        var filters = new Dictionary<string, object?> { ["id_empresa"] = idEmpresa, ["estado"] = 1 };
        if (!string.IsNullOrWhiteSpace(fromEmail)) filters["from_email"] = fromEmail.Trim();
        var result = await QueryListAsync<RaEmailConfiguracionEmpresa>("ObtenerRemitentesEmpresa", "ra_email_configuracion_empresa",
            defaultDbAlias, filters, 1, 2, ct, new[] { "id_email_configuracion_empresa ASC" });
        ct.ThrowIfCancellationRequested();
        return result;
    }
}
