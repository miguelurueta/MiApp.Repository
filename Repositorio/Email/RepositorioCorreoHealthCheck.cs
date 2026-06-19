using MiApp.DTOs.DTOs.Utilidades;

namespace MiApp.Repository.Repositorio.Email;

public sealed class RepositorioCorreoHealthCheck
{
    private readonly IRepositorioCorreo _repositorioCorreo;

    public RepositorioCorreoHealthCheck(IRepositorioCorreo repositorioCorreo)
    {
        _repositorioCorreo = repositorioCorreo;
    }

    public async Task<AppResponses<bool>> CheckAsync(string defaultDbAlias, CancellationToken cancellationToken = default)
    {
        var response = await _repositorioCorreo.ObtenerProveedorAsync("AZURE_ACS", defaultDbAlias, cancellationToken);
        return new AppResponses<bool>
        {
            success = response.success,
            message = response.success ? "Repositorio correo disponible." : response.message,
            data = response.success,
            meta = response.meta,
            errors = response.errors
        };
    }
}
