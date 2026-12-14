using MiApp.Models.Models.Account.Preferencias.Sidebar;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Account.Preferencias.Sidebar;

/// <summary>Proyecciones mínimas de catálogo y vínculos directos, sin credenciales ni elección inversa.</summary>
public interface IIdentidadSidebarRepository
{
    /// <summary>Consulta módulos y estado de la empresa en el catálogo predeterminado existente del servidor.</summary>
    /// <param name="empresaId">Empresa del principal cuya pertenencia se contrasta.</param>
    /// <param name="cancelacion">Cancelación del llamador.</param>
    /// <returns>Módulos de esa empresa, incluso inactivos para distinguir denegación de fallo técnico.</returns>
    Task<IReadOnlyList<ModuloSidebar>> ConsultarModulosSidebarAsync(int empresaId, CancellationToken cancelacion);

    /// <summary>Consulta exclusivamente la identidad de origen y su vínculo directo.</summary>
    /// <param name="origen">Origen obtenido del catálogo autorizado.</param>
    /// <param name="usuarioId">PK del usuario en ese módulo.</param>
    /// <param name="aliasOrigen">Alias del módulo acreditado contra el catálogo y la fábrica.</param>
    /// <param name="cancelacion">Cancelación del llamador.</param>
    /// <returns>Vínculo y vigencia o null por cuenta ausente; un fallo técnico se propaga con causa.</returns>
    Task<IdentidadSidebar?> ConsultarIdentidadSidebarAsync(OrigenUsuarioSidebar origen, uint usuarioId, string aliasOrigen, CancellationToken cancelacion);
}

/// <summary>Reutiliza QueryOptions y el motor actual, seleccionando únicamente columnas acreditadas del esquema.</summary>
public sealed class IdentidadSidebarRepository : IIdentidadSidebarRepository
{
    private readonly IDapperCrudEngine _motor;
    private readonly IDbConnectionFactory _conexiones;

    /// <summary>Recibe el motor de consultas y el catálogo existente de alias.</summary>
    /// <param name="motor">Motor que conserva resultados fallidos y su causa.</param>
    /// <param name="conexiones">Fábrica actual; no se crean ni reconstruyen conexiones desde claims.</param>
    public IdentidadSidebarRepository(IDapperCrudEngine motor, IDbConnectionFactory conexiones)
    {
        _motor = motor; _conexiones = conexiones;
    }

    /// <summary>Lee el catálogo existente mediante su conexión predeterminada de servidor, sin fallback de identidad.</summary>
    /// <param name="empresaId">Empresa positiva a contrastar con el catálogo.</param>
    /// <param name="cancelacion">Cancelación comprobada antes y después de consultar.</param>
    /// <returns>Proyecciones sin passwords, direcciones de servidor ni nombres de bases.</returns>
    public async Task<IReadOnlyList<ModuloSidebar>> ConsultarModulosSidebarAsync(int empresaId, CancellationToken cancelacion)
    {
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            var resultado = await _motor.GetAllAsync<ModuloSidebar>(new QueryOptions
            {
                TableName = "gestor_modulos AS m",
                Columns = ["m.ID_MODULO AS ModuloId", "m.EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA AS EmpresaId",
                    "m.TIPO_MODULO AS TipoModulo", "m.defaultDbAlias AS Alias", "m.ESTADO_MODULO AS EstadoModulo", "e.ESTADO_EMPRESA AS EstadoEmpresa"],
                Joins = ["INNER JOIN empresa_gestion_documental AS e ON e.ID_EMPRESA = m.EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA"],
                Filters = new() { ["m.EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA"] = empresaId }
            });
            cancelacion.ThrowIfCancellationRequested();
            if (!resultado.Success || resultado.Data is null)
                throw new FalloResultadoSidebarException(resultado.ErrorCode, resultado.TotalRecords, resultado.Cause);
            return resultado.Data.ToArray();
        }
        catch (OperationCanceledException) { throw; }
        catch (DatabaseOperationDiagnosticException) { throw; }
        catch (Exception causa)
        {
            var diagnostico = new DatabaseOperationDiagnostics();
            diagnostico.Capture("ConsultarCatalogoModulosSidebar", causa);
            throw new DatabaseOperationDiagnosticException(diagnostico);
        }
    }

    /// <summary>Sigue la relación directa sin consultar passwords ni buscar relaciones inversas.</summary>
    /// <param name="origen">Origen resuelto por el caso de uso, nunca por query/body.</param>
    /// <param name="usuarioId">PK positiva del módulo.</param>
    /// <param name="aliasOrigen">Alias explícito registrado.</param>
    /// <param name="cancelacion">Cancelación comprobada alrededor del motor existente.</param>
    /// <returns>Estado mínimo con vínculo canónico o null por ausencia comprobada.</returns>
    public async Task<IdentidadSidebar?> ConsultarIdentidadSidebarAsync(OrigenUsuarioSidebar origen, uint usuarioId,
        string aliasOrigen, CancellationToken cancelacion)
    {
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            if (usuarioId == 0 || string.IsNullOrWhiteSpace(aliasOrigen)
                || !_conexiones.GetAvailableAliases().Contains(aliasOrigen, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("IDENTITY_TARGET_NOT_ACCREDITED");
            var (tabla, clave, propietario, estado, empresa, vigencia) = origen switch
            {
                OrigenUsuarioSidebar.Gestion => ("remit_dest_interno", "id_Remit_Dest_Int", "id_Remit_Dest_Int", "Estado_Usuario", "EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA", "fecha_limite_acceso"),
                OrigenUsuarioSidebar.Workflow => ("usuario_workflow", "idU_suario", "Relacion_Gestion", "ESTADO_USUARIO", "NULL", "fecha_limite_acceso"),
                OrigenUsuarioSidebar.DocuArchi => ("usuarios_da", "Clave_Usuario", "Relacion_Gestion", "EstadoUsuario", "NULL", "fecha_limite_acceso"),
                OrigenUsuarioSidebar.Radicacion => ("usuario_radicador", "id_usuario", "Relacion_Gestion", "1", "NULL", "NULL"),
                _ => throw new ArgumentOutOfRangeException(nameof(origen))
            };
            var resultado = await _motor.GetAllAsync<IdentidadSidebar>(new QueryOptions
            {
                TableName = tabla, DefaultAlias = aliasOrigen, Filters = new() { [clave] = usuarioId },
                RawSelect = $"{propietario} AS UsuarioGestionId, {empresa} AS EmpresaId, "
                    + $"CASE WHEN {estado} = 1 AND ({vigencia} IS NULL OR {vigencia} >= CURRENT_DATE()) THEN 1 ELSE 0 END AS AccesoVigente"
            });
            cancelacion.ThrowIfCancellationRequested();
            return PreferenciaSidebarRepository.ObtenerFilaUnica(resultado, "ConsultarVinculoDirectoSidebar");
        }
        catch (OperationCanceledException) { throw; }
        catch (DatabaseOperationDiagnosticException) { throw; }
        catch (Exception causa)
        {
            var diagnostico = new DatabaseOperationDiagnostics();
            diagnostico.Capture("ConsultarVinculoDirectoSidebar", causa);
            throw new DatabaseOperationDiagnosticException(diagnostico);
        }
    }
}
