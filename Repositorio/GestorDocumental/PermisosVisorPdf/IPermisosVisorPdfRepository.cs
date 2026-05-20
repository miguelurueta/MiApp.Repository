using System.Text.RegularExpressions;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.GestorDocumental.PermisosVisorPdf;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.PermisosVisorPdf
{
    public interface IPermisosVisorPdfRepository
    {
        Task<AppResponses<VisorPdfPermissionsResponseDto>> GetEffectivePermissionsAsync(string codigoImpl, int idUsuario, string defaultDbAlias);
        Task<AppResponses<SimpleOperationResultDto>> UpsertUserOverridesAsync(string codigoImpl, int idUsuario, List<PermissionOverrideItemDto> overrides, string defaultDbAlias);
        Task<AppResponses<SimpleOperationResultDto>> DeleteUserOverrideAsync(string codigoImpl, int idUsuario, string codigoPermiso, string defaultDbAlias);
    }

    public sealed class PermisosVisorPdfRepository : IPermisosVisorPdfRepository
    {
        private static readonly Regex SafeCodeRegex = new("^[A-Za-z0-9_\\.]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _engine;
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public PermisosVisorPdfRepository(IDapperCrudEngine engine, IDbConnectionFactory dbConnectionFactory)
        {
            _engine = engine;
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<VisorPdfPermissionsResponseDto>> GetEffectivePermissionsAsync(string codigoImpl, int idUsuario, string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return ValidationPermissions("defaulalias", "DefaultDbAlias requerido");
                }

                if (string.IsNullOrWhiteSpace(codigoImpl) || !SafeCodeRegex.IsMatch(codigoImpl))
                {
                    return ValidationPermissions("codigoImpl", "CodigoImplementacion invalido");
                }

                if (idUsuario <= 0)
                {
                    return ValidationPermissions("idUsuario", "IdUsuario invalido");
                }

                var implId = await ResolveImplementationIdAsync(codigoImpl, defaultDbAlias);
                if (implId <= 0)
                {
                    return ValidationPermissions("codigoImpl", "Implementacion no encontrada");
                }

                var catalog = await GetCatalogAsync(defaultDbAlias);
                if (!catalog.success)
                {
                    return new AppResponses<VisorPdfPermissionsResponseDto>
                    {
                        success = false,
                        message = catalog.message,
                        data = new VisorPdfPermissionsResponseDto(),
                        meta = catalog.meta,
                        errors = catalog.errors
                    };
                }

                var defaults = await GetImplDefaultMapAsync(implId, defaultDbAlias);
                var overrides = await GetUserOverrideMapAsync(implId, idUsuario, defaultDbAlias);
                var profileId = await ResolveActiveProfileIdAsync(implId, idUsuario, defaultDbAlias);
                var profilePerms = profileId > 0
                    ? await GetProfilePermissionsMapAsync(profileId, defaultDbAlias)
                    : new Dictionary<int, bool>();

                var permissions = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                var sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                foreach (var item in catalog.data)
                {
                    if (overrides.TryGetValue(item.IdPermiso, out var overrideValue))
                    {
                        permissions[item.CodigoPermiso] = overrideValue;
                        sources[item.CodigoPermiso] = "usuario_override";
                        continue;
                    }

                    if (profilePerms.TryGetValue(item.IdPermiso, out var profileValue))
                    {
                        permissions[item.CodigoPermiso] = profileValue;
                        sources[item.CodigoPermiso] = "perfil_activo";
                        continue;
                    }

                    if (defaults.TryGetValue(item.IdPermiso, out var defaultValue))
                    {
                        permissions[item.CodigoPermiso] = defaultValue;
                        sources[item.CodigoPermiso] = "default_implementacion";
                        continue;
                    }

                    permissions[item.CodigoPermiso] = false;
                    sources[item.CodigoPermiso] = "fallback_deny";
                }

                return new AppResponses<VisorPdfPermissionsResponseDto>
                {
                    success = true,
                    message = "OK",
                    data = new VisorPdfPermissionsResponseDto
                    {
                        CodigoImplementacion = codigoImpl.Trim(),
                        IdUsuario = idUsuario,
                        Permissions = permissions,
                        Sources = sources,
                        GeneratedAt = DateTime.UtcNow
                    },
                    meta = new AppMeta { Status = "success", Total = permissions.Count },
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return ErrorPermissions("GetEffectivePermissionsAsync", ex.Message);
            }
        }

        public async Task<AppResponses<SimpleOperationResultDto>> UpsertUserOverridesAsync(string codigoImpl, int idUsuario, List<PermissionOverrideItemDto> overrides, string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return ValidationOperation("defaulalias", "DefaultDbAlias requerido");
                }

                if (string.IsNullOrWhiteSpace(codigoImpl) || !SafeCodeRegex.IsMatch(codigoImpl))
                {
                    return ValidationOperation("codigoImpl", "CodigoImplementacion invalido");
                }

                if (idUsuario <= 0)
                {
                    return ValidationOperation("idUsuario", "IdUsuario invalido");
                }

                if (overrides == null || overrides.Count == 0)
                {
                    return ValidationOperation("overrides", "Overrides requeridos");
                }

                var implId = await ResolveImplementationIdAsync(codigoImpl, defaultDbAlias);
                if (implId <= 0)
                {
                    return ValidationOperation("codigoImpl", "Implementacion no encontrada");
                }

                var catalog = await GetCatalogAsync(defaultDbAlias);
                if (!catalog.success)
                {
                    return new AppResponses<SimpleOperationResultDto>
                    {
                        success = false,
                        message = catalog.message,
                        data = new SimpleOperationResultDto(),
                        meta = catalog.meta,
                        errors = catalog.errors
                    };
                }

                var codeToId = catalog.data.ToDictionary(x => x.CodigoPermiso, x => x.IdPermiso, StringComparer.OrdinalIgnoreCase);
                var processed = 0;

                using var conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                using var trans = conn.BeginTransaction();
                try
                {
                    foreach (var item in overrides)
                    {
                        if (item == null || string.IsNullOrWhiteSpace(item.CodigoPermiso))
                        {
                            continue;
                        }

                        if (!codeToId.TryGetValue(item.CodigoPermiso.Trim(), out var idPerm))
                        {
                            continue;
                        }

                        if (item.Permitido is not (0 or 1))
                        {
                            continue;
                        }

                        var exists = await _engine.GetAllBeginTransAsync<UserOverrideRow>(new QueryOptions
                        {
                            TableName = "ra_vis_per_usuario_override",
                            DefaultAlias = defaultDbAlias.Trim(),
                            Columns = ["id_usuario", "id_impl", "id_perm"],
                            Filters = new Dictionary<string, object>
                            {
                                ["id_usuario"] = idUsuario,
                                ["id_impl"] = implId,
                                ["id_perm"] = idPerm
                            },
                            Limit = 1
                        }, conn, trans, OptionForUpdate: true);

                        if (!exists.Success)
                        {
                            trans.Rollback();
                            return ErrorOperation("upsert", exists.ErrorMessage);
                        }

                        if (exists.Data.Any())
                        {
                            var updResult = await _engine.UpdateBeginTransAsync(new QueryOptions
                            {
                                TableName = "ra_vis_per_usuario_override",
                                DefaultAlias = defaultDbAlias.Trim(),
                                Filters = new Dictionary<string, object>
                                {
                                    ["id_usuario"] = idUsuario,
                                    ["id_impl"] = implId,
                                    ["id_perm"] = idPerm
                                },
                                UpdateValues = new Dictionary<string, object?>
                                {
                                    ["permitido"] = item.Permitido,
                                    ["motivo"] = item.Motivo ?? string.Empty,
                                    ["estado"] = 1
                                }
                            }, conn, trans, "PermisosVisorPdfRepository");

                            if (!updResult.Success)
                            {
                                trans.Rollback();
                                return ErrorOperation("upsert", updResult.ErrorMessage);
                            }
                        }
                        else
                        {
                            var insResult = await _engine.InsertBeginTrandAsync(new QueryOptions
                            {
                                TableName = "ra_vis_per_usuario_override",
                                DefaultAlias = defaultDbAlias.Trim(),
                                CampoParameterRegla =
                                [
                                    BuildField("id_usuario"),
                                    BuildField("id_impl"),
                                    BuildField("id_perm"),
                                    BuildField("permitido"),
                                    BuildField("motivo"),
                                    BuildField("estado")
                                ],
                                ReglasValidacionCampo = new Dictionary<string, object>
                                {
                                    ["id_usuario"] = idUsuario,
                                    ["id_impl"] = implId,
                                    ["id_perm"] = idPerm,
                                    ["permitido"] = item.Permitido,
                                    ["motivo"] = (object?)(item.Motivo ?? string.Empty) ?? string.Empty,
                                    ["estado"] = 1
                                }
                            }, new
                            {
                                id_usuario = idUsuario,
                                id_impl = implId,
                                id_perm = idPerm,
                                permitido = item.Permitido,
                                motivo = item.Motivo ?? string.Empty,
                                estado = 1
                            }, "PermisosVisorPdfRepository", conn, trans, returnKey: false);

                            if (!insResult.Success)
                            {
                                trans.Rollback();
                                return ErrorOperation("upsert", insResult.ErrorMessage);
                            }
                        }

                        processed++;
                    }

                    trans.Commit();
                }
                catch
                {
                    try
                    {
                        trans.Rollback();
                    }
                    catch
                    {
                        // no-op
                    }

                    throw;
                }

                return new AppResponses<SimpleOperationResultDto>
                {
                    success = true,
                    message = "OK",
                    data = new SimpleOperationResultDto
                    {
                        CodigoImplementacion = codigoImpl.Trim(),
                        IdUsuario = idUsuario,
                        Procesados = processed
                    },
                    meta = new AppMeta { Status = "success" },
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return ErrorOperation("upsert", ex.Message);
            }
        }

        public async Task<AppResponses<SimpleOperationResultDto>> DeleteUserOverrideAsync(string codigoImpl, int idUsuario, string codigoPermiso, string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return ValidationOperation("defaulalias", "DefaultDbAlias requerido");
                }

                if (string.IsNullOrWhiteSpace(codigoImpl) || !SafeCodeRegex.IsMatch(codigoImpl))
                {
                    return ValidationOperation("codigoImpl", "CodigoImplementacion invalido");
                }

                if (idUsuario <= 0)
                {
                    return ValidationOperation("idUsuario", "IdUsuario invalido");
                }

                if (string.IsNullOrWhiteSpace(codigoPermiso) || !SafeCodeRegex.IsMatch(codigoPermiso))
                {
                    return ValidationOperation("codigoPermiso", "CodigoPermiso invalido");
                }

                var implId = await ResolveImplementationIdAsync(codigoImpl, defaultDbAlias);
                if (implId <= 0)
                {
                    return ValidationOperation("codigoImpl", "Implementacion no encontrada");
                }

                var catalog = await GetCatalogAsync(defaultDbAlias);
                var perm = catalog.data.FirstOrDefault(x => string.Equals(x.CodigoPermiso, codigoPermiso.Trim(), StringComparison.OrdinalIgnoreCase));
                if (perm == null)
                {
                    return ValidationOperation("codigoPermiso", "Permiso no encontrado");
                }

                using var conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                using var trans = conn.BeginTransaction();
                var del = await _engine.DeleteBeginTransAsync<object>(new QueryOptions
                {
                    TableName = "ra_vis_per_usuario_override",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Filters = new Dictionary<string, object>
                    {
                        ["id_usuario"] = idUsuario,
                        ["id_impl"] = implId,
                        ["id_perm"] = perm.IdPermiso
                    }
                }, conn, trans);

                if (!del.Success)
                {
                    trans.Rollback();
                    return ErrorOperation("delete", del.ErrorMessage);
                }
                trans.Commit();

                return new AppResponses<SimpleOperationResultDto>
                {
                    success = true,
                    message = "OK",
                    data = new SimpleOperationResultDto
                    {
                        CodigoImplementacion = codigoImpl.Trim(),
                        IdUsuario = idUsuario,
                        Procesados = del.TotalRecords ?? 0
                    },
                    meta = new AppMeta { Status = "success" },
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return ErrorOperation("delete", ex.Message);
            }
        }

        private async Task<int> ResolveImplementationIdAsync(string codigoImpl, string alias)
        {
            var result = await _engine.GetAllAsync<ImplementationRow>(new QueryOptions
            {
                TableName = "ra_vis_per_implementacion",
                DefaultAlias = alias.Trim(),
                Columns = ["id_impl AS IdImpl", "codigo_impl", "estado"],
                Filters = new Dictionary<string, object>
                {
                    ["codigo_impl"] = codigoImpl.Trim(),
                    ["estado"] = 1
                },
                Limit = 1
            });

            if (!result.Success)
            {
                return 0;
            }

            return result.Data.FirstOrDefault()?.IdImpl ?? 0;
        }

        private async Task<AppResponses<List<PermissionCatalogRow>>> GetCatalogAsync(string alias)
        {
            var result = await _engine.GetAllAsync<PermissionCatalogRow>(new QueryOptions
            {
                TableName = "ra_vis_per_permiso",
                DefaultAlias = alias.Trim(),
                Columns = ["id_perm AS IdPermiso", "codigo_perm AS CodigoPermiso", "estado"],
                Filters = new Dictionary<string, object>
                {
                    ["estado"] = 1
                },
                OrderByFields = [new OrderByField { Column = "codigo_perm", Direction = "ASC" }]
            });

            if (!result.Success)
            {
                return new AppResponses<List<PermissionCatalogRow>>
                {
                    success = false,
                    message = "Error consultando catalogo de permisos",
                    data = [],
                    meta = new AppMeta { Status = "error" },
                    errors =
                    [
                        new AppError
                        {
                            Type = "Repository",
                            Field = "ra_vis_per_permiso",
                            Message = result.ErrorMessage
                        }
                    ]
                };
            }

            return new AppResponses<List<PermissionCatalogRow>>
            {
                success = true,
                message = "OK",
                data = result.Data.ToList(),
                meta = new AppMeta { Status = "success" },
                errors = []
            };
        }

        private async Task<Dictionary<int, bool>> GetImplDefaultMapAsync(int idImpl, string alias)
        {
            var result = await _engine.GetAllAsync<PermissionValueRow>(new QueryOptions
            {
                TableName = "ra_vis_per_impl_perm_default",
                DefaultAlias = alias.Trim(),
                Columns = ["id_perm AS IdPermiso", "permitido AS Permitido"],
                Filters = new Dictionary<string, object>
                {
                    ["id_impl"] = idImpl
                }
            });

            return result.Success
                ? result.Data.GroupBy(x => x.IdPermiso).ToDictionary(g => g.Key, g => g.First().Permitido == 1)
                : new Dictionary<int, bool>();
        }

        private async Task<Dictionary<int, bool>> GetUserOverrideMapAsync(int idImpl, int idUsuario, string alias)
        {
            var result = await _engine.GetAllAsync<PermissionValueRow>(new QueryOptions
            {
                TableName = "ra_vis_per_usuario_override",
                DefaultAlias = alias.Trim(),
                Columns = ["id_perm AS IdPermiso", "permitido AS Permitido", "estado"],
                Filters = new Dictionary<string, object>
                {
                    ["id_impl"] = idImpl,
                    ["id_usuario"] = idUsuario,
                    ["estado"] = 1
                }
            });

            return result.Success
                ? result.Data.GroupBy(x => x.IdPermiso).ToDictionary(g => g.Key, g => g.First().Permitido == 1)
                : new Dictionary<int, bool>();
        }

        private async Task<int> ResolveActiveProfileIdAsync(int idImpl, int idUsuario, string alias)
        {
            var result = await _engine.GetAllAsync<UserProfileRow>(new QueryOptions
            {
                TableName = "ra_vis_per_usuario_perfil",
                DefaultAlias = alias.Trim(),
                Columns = ["id_perfil AS IdPerfil", "estado", "fecha_inicio AS FechaInicio", "fecha_fin AS FechaFin"],
                Filters = new Dictionary<string, object>
                {
                    ["id_impl"] = idImpl,
                    ["id_usuario"] = idUsuario,
                    ["estado"] = 1
                }
            });

            if (!result.Success)
            {
                return 0;
            }

            var today = DateTime.Today;
            var active = result.Data.FirstOrDefault(x =>
                (!x.FechaInicio.HasValue || x.FechaInicio.Value.Date <= today) &&
                (!x.FechaFin.HasValue || x.FechaFin.Value.Date >= today));

            return active?.IdPerfil ?? 0;
        }

        private async Task<Dictionary<int, bool>> GetProfilePermissionsMapAsync(int idPerfil, string alias)
        {
            var result = await _engine.GetAllAsync<PermissionValueRow>(new QueryOptions
            {
                TableName = "ra_vis_per_perfil_permiso",
                DefaultAlias = alias.Trim(),
                Columns = ["id_perm AS IdPermiso", "permitido AS Permitido"],
                Filters = new Dictionary<string, object>
                {
                    ["id_perfil"] = idPerfil
                }
            });

            return result.Success
                ? result.Data.GroupBy(x => x.IdPermiso).ToDictionary(g => g.Key, g => g.First().Permitido == 1)
                : new Dictionary<int, bool>();
        }

        private static CampoParameterRegla BuildField(string name)
        {
            return new CampoParameterRegla
            {
                Nombre = name,
                CampoTipo = new CampoTipo
                {
                    Tipo = "object",
                    EsUnico = false
                }
            };
        }

        private static AppResponses<VisorPdfPermissionsResponseDto> ValidationPermissions(string field, string message)
        {
            return new AppResponses<VisorPdfPermissionsResponseDto>
            {
                success = false,
                message = message,
                data = new VisorPdfPermissionsResponseDto(),
                meta = new AppMeta { Status = "validation" },
                errors =
                [
                    new AppError
                    {
                        Type = "Validation",
                        Field = field,
                        Message = message
                    }
                ]
            };
        }

        private static AppResponses<VisorPdfPermissionsResponseDto> ErrorPermissions(string field, string details)
        {
            return new AppResponses<VisorPdfPermissionsResponseDto>
            {
                success = false,
                message = "Error consultando permisos",
                data = new VisorPdfPermissionsResponseDto(),
                meta = new AppMeta { Status = "error" },
                errors =
                [
                    new AppError
                    {
                        Type = "Exception",
                        Field = field,
                        Message = details
                    }
                ]
            };
        }

        private static AppResponses<SimpleOperationResultDto> ValidationOperation(string field, string message)
        {
            return new AppResponses<SimpleOperationResultDto>
            {
                success = false,
                message = message,
                data = new SimpleOperationResultDto(),
                meta = new AppMeta { Status = "validation" },
                errors =
                [
                    new AppError
                    {
                        Type = "Validation",
                        Field = field,
                        Message = message
                    }
                ]
            };
        }

        private static AppResponses<SimpleOperationResultDto> ErrorOperation(string field, string details)
        {
            return new AppResponses<SimpleOperationResultDto>
            {
                success = false,
                message = "Error operando overrides",
                data = new SimpleOperationResultDto(),
                meta = new AppMeta { Status = "error" },
                errors =
                [
                    new AppError
                    {
                        Type = "Exception",
                        Field = field,
                        Message = details
                    }
                ]
            };
        }

        private sealed class ImplementationRow
        {
            public int IdImpl { get; set; }
        }

        private sealed class PermissionCatalogRow
        {
            public int IdPermiso { get; set; }
            public string CodigoPermiso { get; set; } = string.Empty;
        }

        private sealed class PermissionValueRow
        {
            public int IdPermiso { get; set; }
            public int Permitido { get; set; }
        }

        private sealed class UserProfileRow
        {
            public int IdPerfil { get; set; }
            public DateTime? FechaInicio { get; set; }
            public DateTime? FechaFin { get; set; }
        }

        private sealed class UserOverrideRow
        {
            public int IdUsuario { get; set; }
            public int IdImpl { get; set; }
            public int IdPerm { get; set; }
        }
    }
}

