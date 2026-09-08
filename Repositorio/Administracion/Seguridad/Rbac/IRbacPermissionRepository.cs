using MiApp.DTOs.DTOs.Administracion.Seguridad.Rbac;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Administracion.Seguridad.Rbac;

public interface IRbacPermissionRepository
{
    Task<IReadOnlyList<EffectivePermissionDto>> GetEffectivePermissionsAsync(uint userId, string defaultAlias);
    Task<EffectivePermissionsResolutionDto> ResolveEffectivePermissionsAsync(uint userId, string defaultAlias);
    Task<IReadOnlyList<MenuPermissionRequirementDto>> GetMenuRequirementsAsync(uint menuId, string defaultAlias);
    Task<MenuPermissionResolutionDto> ResolveMenuPermissionsAsync(string defaultAlias);
}

public sealed class RbacPermissionRepository : IRbacPermissionRepository
{
    private readonly IDapperCrudEngine _engine;

    public RbacPermissionRepository(IDapperCrudEngine engine) => _engine = engine;

    public async Task<IReadOnlyList<EffectivePermissionDto>> GetEffectivePermissionsAsync(uint userId, string defaultAlias)
    {
        var result = await ResolveEffectivePermissionsAsync(userId, defaultAlias);
        return result.Permissions;
    }

    public async Task<EffectivePermissionsResolutionDto> ResolveEffectivePermissionsAsync(uint userId, string defaultAlias)
    {
        try
        {
            var profiles = await _engine.GetAllAsync<UserProfileRow>(new QueryOptions
            {
                TableName = "adm_usuario_perfil",
                DefaultAlias = defaultAlias.Trim(),
                Columns = ["id_perfil AS ProfileId"],
                Filters = new Dictionary<string, object> { ["id_Remit_Dest_Int"] = userId, ["activo"] = 1 }
            });
            if (!profiles.Success) return Unavailable();
            if (!profiles.Data.Any()) return Available([]);

            var enabledProfiles = await _engine.GetAllAsync<UserProfileRow>(Options("adm_perfil", defaultAlias, ["id_perfil AS ProfileId"], "activo", 1));
            if (!enabledProfiles.Success) return Unavailable();

            var enabledProfileIds = enabledProfiles.Data.Select(x => x.ProfileId).ToHashSet();
            var activeProfiles = profiles.Data.Select(x => x.ProfileId).Where(enabledProfileIds.Contains).Distinct().ToHashSet();
            if (activeProfiles.Count == 0) return Available([]);

            var assignments = await _engine.GetAllAsync<ProfilePermissionRow>(Options("adm_perfil_permiso", defaultAlias, ["id_perfil AS ProfileId", "id_permiso AS PermissionId"], "activo", 1));
            if (!assignments.Success) return Unavailable();

            var permissionIds = assignments.Data
                .Where(x => activeProfiles.Contains(x.ProfileId))
                .Select(x => x.PermissionId)
                .Distinct()
                .ToHashSet();
            if (permissionIds.Count == 0) return Available([]);

            var permissions = await _engine.GetAllAsync<PermissionRow>(Options("adm_permiso", defaultAlias, ["id_permiso AS PermissionId", "codigo AS Code"], "activo", 1));
            if (!permissions.Success) return Unavailable();

            return Available(permissions.Data
                .Where(x => permissionIds.Contains(x.PermissionId))
                .Select(x => new EffectivePermissionDto { Code = x.Code })
                .OrderBy(x => x.Code, StringComparer.Ordinal)
                .ToList());
        }
        catch
        {
            // El detalle queda fuera de este contrato para no propagar SQL ni secretos.
            return Unavailable();
        }
    }

    public async Task<IReadOnlyList<MenuPermissionRequirementDto>> GetMenuRequirementsAsync(uint menuId, string defaultAlias)
    {
        var resolution = await ResolveMenuPermissionsAsync(defaultAlias);
        return resolution.Requirements.Where(x => x.MenuId == menuId).ToList();
    }

    public async Task<MenuPermissionResolutionDto> ResolveMenuPermissionsAsync(string defaultAlias)
    {
        try
        {
            var mappings = await _engine.GetAllAsync<MenuPermissionMappingRow>(new QueryOptions
            {
                TableName = "adm_menu_permiso",
                DefaultAlias = defaultAlias.Trim(),
                Columns = ["id_menu_principal AS MenuId", "id_permiso AS PermissionId"],
                Filters = new Dictionary<string, object> { ["activo"] = 1 }
            });
            if (!mappings.Success) return UnavailableMenuPermissions();

            var protectedIds = mappings.Data.Select(x => x.MenuId).Distinct().ToHashSet();
            if (!mappings.Data.Any())
                return AvailableMenuPermissions(protectedIds, []);

            var permissionIds = mappings.Data.Select(x => x.PermissionId).Distinct().ToHashSet();
            var permissions = await _engine.GetAllAsync<PermissionRow>(new QueryOptions
            {
                TableName = "adm_permiso",
                DefaultAlias = defaultAlias.Trim(),
                Columns = ["id_permiso AS PermissionId", "codigo AS Code"],
                Filters = new Dictionary<string, object> { ["activo"] = 1 }
            });
            if (!permissions.Success) return UnavailableMenuPermissions();

            var activeCodes = permissions.Data
                .Where(x => permissionIds.Contains(x.PermissionId) && !string.IsNullOrWhiteSpace(x.Code))
                .ToDictionary(x => x.PermissionId, x => x.Code, EqualityComparer<uint>.Default);
            var requirements = mappings.Data
                .Where(x => activeCodes.ContainsKey(x.PermissionId))
                .Select(x => new MenuPermissionRequirementDto { MenuId = x.MenuId, PermissionCode = activeCodes[x.PermissionId] })
                .ToList();
            return AvailableMenuPermissions(protectedIds, requirements);
        }
        catch
        {
            // Missing/incompatible administrative schema is a fail-closed state.
            return UnavailableMenuPermissions();
        }
    }

    private static QueryOptions Options(string table, string alias, string[] columns, string filter, object value) => new() { TableName = table, DefaultAlias = alias.Trim(), Columns = columns.ToList(), Filters = new Dictionary<string, object> { [filter] = value } };
    private static QueryOptions Options(string table, string alias, string[] columns, string[] filters, object value) => Options(table, alias, columns, filters[0], value);
    private static EffectivePermissionsResolutionDto Available(IReadOnlyList<EffectivePermissionDto> permissions) => new() { SourceAvailable = true, Permissions = permissions };
    private static EffectivePermissionsResolutionDto Unavailable() => new() { SourceAvailable = false, Permissions = [] };
    private static MenuPermissionResolutionDto AvailableMenuPermissions(IReadOnlySet<uint> protectedIds, IReadOnlyList<MenuPermissionRequirementDto> requirements) => new() { SourceAvailable = true, ProtectedMenuIds = protectedIds, Requirements = requirements };
    private static MenuPermissionResolutionDto UnavailableMenuPermissions() => new() { SourceAvailable = false, ProtectedMenuIds = new HashSet<uint>(), Requirements = [] };
    private sealed class UserProfileRow { public uint ProfileId { get; set; } }
    private sealed class ProfilePermissionRow { public uint ProfileId { get; set; } public uint PermissionId { get; set; } }
    private sealed class MenuPermissionMappingRow { public uint MenuId { get; set; } public uint PermissionId { get; set; } }
    private sealed class MenuPermissionRow { public uint PermissionId { get; set; } }
    private sealed class PermissionRow { public uint PermissionId { get; set; } public string Code { get; set; } = string.Empty; }
}
