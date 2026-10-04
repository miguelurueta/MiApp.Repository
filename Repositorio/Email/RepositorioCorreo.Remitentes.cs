using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Email;

namespace MiApp.Repository.Repositorio.Email;

public sealed partial class RepositorioCorreo
{
    public Task<AppResponses<List<RaEmailConfiguracionEmpresa>>> ObtenerRemitentesEmpresaAsync(
        int idEmpresa,
        string? fromEmail,
        string defaultDbAlias,
        CancellationToken cancellationToken = default)
    {
        if (idEmpresa <= 0)
            return Task.FromResult(Failure<List<RaEmailConfiguracionEmpresa>>(
                "EMAIL_COMPANY_REQUIRED",
                "La empresa es obligatoria.",
                []));

        var filters = new Dictionary<string, object?>
        {
            ["id_empresa"] = idEmpresa,
            ["estado"] = 1
        };
        if (!string.IsNullOrWhiteSpace(fromEmail))
            filters["from_email"] = fromEmail.Trim().ToLowerInvariant();

        // Dos filas bastan para distinguir configuracion unica de ambigua.
        return QueryListAsync<RaEmailConfiguracionEmpresa>(
            "ObtenerRemitentesEmpresa",
            "ra_email_configuracion_empresa",
            defaultDbAlias,
            filters,
            1,
            2,
            cancellationToken,
            new[] { "from_email ASC" });
    }
}
