using System.Text.RegularExpressions;
using System.Linq;
using MiApp.Models.Models.GestorDocumental.EliminarDocumento;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.EliminarDocumento
{
    public interface IStorageDeleteLookupRepository
    {
        Task<bool> ExistsGabineteInSystem1Async(string nombreGabinete, string defaultDbAlias);
        Task<StorageDeleteLookupModel?> GetLatestLogByIdAndGabineteAsync(long idAlmacen, string nombreGabinete, string defaultDbAlias);
        Task<StorageDeleteLookupModel?> GetLatestWorkflowLogByIdAndGabineteAsync(long idAlmacen, string nombreGabinete, string defaultDbAlias);
        Task<int> CountSignedVersionsAsync(long idAlmacen, string nombreGabinete, string defaultDbAlias);
        Task<bool> HasExpedienteLinkAsync(long idAlmacen, string defaultDbAlias);
        Task<bool> IsAnyLinkedExpedienteClosedAsync(long idAlmacen, string defaultDbAlias);
        Task<StorageDeleteExpedienteRestrictionState> ResolveExpedienteStateByDocumentAsync(long idAlmacen, string nombreGabinete, string defaultDbAlias);
        Task<bool> HasMasterDeleteByGabineteAsync(long usuarioId, string nombreGabinete, string defaultDbAlias);
        Task<StorageGabineteDeletePermission?> GetGroupGabineteDeletePermissionAsync(int idGrupoDocuarchi, string nombreGabinete, string defaultDbAlias);
        Task<StorageGabineteDeletePermission?> GetUserGabineteDeletePermissionAsync(long idUsuarioDa, string nombreGabinete, string defaultDbAlias);
        Task<long?> GetInventarioIdByDocumentAsync(string nombreGabinete, long idAlmacen, string defaultDbAlias);
        Task<string?> GetRadicadoByInventarioIdAsync(long idInventario, string defaultDbAlias);
        Task<string?> GetGabineteOwnerByIdAsync(string nombreGabinete, long idAlmacen, string defaultDbAlias);
        Task<long?> GetSharedDocumentRecordIdByImageAndGabineteAsync(long idAlmacen, string nombreGabinete, string defaultDbAlias);
        Task<bool> ExistsSharedDocumentRecordAsync(long idRegistroDocumentoCompartido, string defaultDbAlias);
        Task<long?> GetProduccionRecordIdByDocumentoGabineteAsync(long idAlmacen, string nombreGabinete, string defaultDbAlias);
        Task<string?> GetRadicadoByProduccionRecordIdAsync(long idRegistroProduccionDocumental, string defaultDbAlias);
    }

    public sealed class StorageDeleteLookupRepository : IStorageDeleteLookupRepository
    {
        private static readonly Regex SqlIdentifierRegex = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _engine;

        public StorageDeleteLookupRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<bool> ExistsGabineteInSystem1Async(string nombreGabinete, string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var gabinete = nombreGabinete.Trim();
            if (!SqlIdentifierRegex.IsMatch(gabinete))
            {
                throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<System1GabineteRow>(
                new QueryOptions
                {
                    TableName = "system1",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "id_gabinete AS IdGabinete"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["nombre"] = gabinete
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            return result.Data.Any();
        }

        public async Task<StorageDeleteLookupModel?> GetLatestLogByIdAndGabineteAsync(long idAlmacen, string nombreGabinete, string defaultDbAlias)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var gabinete = nombreGabinete.Trim();
            if (!SqlIdentifierRegex.IsMatch(gabinete))
            {
                throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteLookupModel>(
                new QueryOptions
                {
                    TableName = "logdocuarchi",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "GABINETE AS NombreGabinete",
                        "USER_PROPIETARIO AS UsuarioPropietario",
                        "ID_TAREA_WF AS IdTareaWorkflow",
                        "ID_RUTA_WF AS IdRutaWorkflow",
                        "DESC_OP AS LastOperation"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["id_tran"] = idAlmacen,
                        ["gabinete"] = gabinete
                    },
                    OrderByFields =
                    [
                        new OrderByField { Column = "DATE_TRANS", Direction = "DESC" },
                        new OrderByField { Column = "HORA_REGISTRO", Direction = "DESC" }
                    ],
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<StorageDeleteLookupModel?> GetLatestWorkflowLogByIdAndGabineteAsync(long idAlmacen, string nombreGabinete, string defaultDbAlias)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var gabinete = nombreGabinete.Trim();
            if (!SqlIdentifierRegex.IsMatch(gabinete))
            {
                throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteLookupModel>(
                new QueryOptions
                {
                    TableName = "logdocuarchi",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "GABINETE AS NombreGabinete",
                        "USER_PROPIETARIO AS UsuarioPropietario",
                        "ID_TAREA_WF AS IdTareaWorkflow",
                        "ID_RUTA_WF AS IdRutaWorkflow",
                        "DESC_OP AS LastOperation"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["id_tran"] = idAlmacen,
                        ["GABINETE"] = gabinete
                    },
                    RawConditions =
                    [
                        "AND ID_TAREA_WF IS NOT NULL",
                        "AND ID_TAREA_WF > 0"
                    ],
                    OrderByFields =
                    [
                        new OrderByField { Column = "DATE_TRANS", Direction = "DESC" },
                        new OrderByField { Column = "HORA_REGISTRO", Direction = "DESC" }
                    ],
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<int> CountSignedVersionsAsync(long idAlmacen, string nombreGabinete, string defaultDbAlias)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var gabinete = nombreGabinete.Trim();
            if (!SqlIdentifierRegex.IsMatch(gabinete))
            {
                throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteSignedVersionRow>(
                new QueryOptions
                {
                    TableName = "ra_cert_registro_certificado_archivo",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "id_registro_certificado_archivo AS IdRegistro"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["id_archivo"] = idAlmacen,
                        ["nombre_gabinete"] = gabinete
                    },
                    Limit = 2
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            return result.Data.Count();
        }

        public async Task<bool> HasExpedienteLinkAsync(long idAlmacen, string defaultDbAlias)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteExpedienteRow>(
                new QueryOptions
                {
                    TableName = "ra_cert_indice_expediente",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "id_cert_indice_expediente AS IdCertIndiceExpediente"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["registro_producion_documental_ID_REGISTRO_PRODUCION_DOCUMENTAL"] = idAlmacen
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            return result.Data.Any();
        }

        public async Task<bool> IsAnyLinkedExpedienteClosedAsync(long idAlmacen, string defaultDbAlias)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var linkedResult = await _engine.GetAllAsync<StorageDeleteExpedienteLinkRow>(
                new QueryOptions
                {
                    TableName = "ra_cert_indice_expediente",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "expediente_archivo_ID_EXPEDIENTE AS IdExpediente"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["registro_producion_documental_ID_REGISTRO_PRODUCION_DOCUMENTAL"] = idAlmacen
                    }
                });

            if (linkedResult == null || !linkedResult.Success)
            {
                throw new InvalidOperationException(linkedResult?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            var expedienteIds = linkedResult.Data
                .Select(x => x.IdExpediente)
                .Where(x => x > 0)
                .Distinct()
                .ToList();

            if (expedienteIds.Count == 0)
            {
                return false;
            }

            foreach (var expedienteId in expedienteIds)
            {
                var expedienteResult = await _engine.GetAllAsync<StorageDeleteExpedienteStateRow>(
                    new QueryOptions
                    {
                        TableName = "expediente_archivo",
                        DefaultAlias = defaultDbAlias.Trim(),
                        Columns =
                        [
                            "ESTADO_EXPEDIENTE AS EstadoExpediente"
                        ],
                        Filters = new Dictionary<string, object>
                        {
                            ["ID_EXPEDIENTE"] = expedienteId
                        },
                        Limit = 1
                    });

                if (expedienteResult == null || !expedienteResult.Success)
                {
                    throw new InvalidOperationException(expedienteResult?.ErrorMessage ?? "Sin respuesta del motor de datos");
                }

                var expedienteState = expedienteResult.Data.FirstOrDefault();
                if (expedienteState != null && expedienteState.EstadoExpediente != 1)
                {
                    return true;
                }
            }

            return false;
        }

        public async Task<StorageDeleteExpedienteRestrictionState> ResolveExpedienteStateByDocumentAsync(
            long idAlmacen,
            string nombreGabinete,
            string defaultDbAlias)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var gabinete = nombreGabinete.Trim();
            if (!SqlIdentifierRegex.IsMatch(gabinete))
            {
                throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var alias = defaultDbAlias.Trim();
            var produccionRecordId = await GetProduccionRecordIdByDocumentoGabineteAsync(
                idAlmacen,
                gabinete,
                alias);

            if (!produccionRecordId.HasValue || produccionRecordId.Value <= 0)
            {
                return StorageDeleteExpedienteRestrictionState.Empty();
            }

            var linkedResult = await _engine.GetAllAsync<StorageDeleteExpedienteLinkRow>(
                new QueryOptions
                {
                    TableName = "ra_cert_indice_expediente",
                    DefaultAlias = alias,
                    Columns =
                    [
                        "expediente_archivo_ID_EXPEDIENTE AS IdExpediente"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["registro_producion_documental_ID_REGISTRO_PRODUCION_DOCUMENTAL"] = produccionRecordId.Value
                    }
                });

            if (linkedResult == null || !linkedResult.Success)
            {
                throw new InvalidOperationException(linkedResult?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            var expedienteIds = linkedResult.Data
                .Select(x => x.IdExpediente)
                .Where(x => x > 0)
                .Distinct()
                .ToList();

            if (expedienteIds.Count == 0)
            {
                return new StorageDeleteExpedienteRestrictionState
                {
                    HasProduccionRecord = true,
                    ProduccionRecordId = produccionRecordId.Value,
                    HasExpedienteLink = false,
                    IsExpedienteClosed = false
                };
            }

            var hasMissingExpediente = false;
            foreach (var expedienteId in expedienteIds)
            {
                var expedienteResult = await _engine.GetAllAsync<StorageDeleteExpedienteStateRow>(
                    new QueryOptions
                    {
                        TableName = "expediente_archivo",
                        DefaultAlias = alias,
                        Columns =
                        [
                            "ESTADO_EXPEDIENTE AS EstadoExpediente"
                        ],
                        Filters = new Dictionary<string, object>
                        {
                            ["ID_EXPEDIENTE"] = expedienteId
                        },
                        Limit = 1
                    });

                if (expedienteResult == null || !expedienteResult.Success)
                {
                    throw new InvalidOperationException(expedienteResult?.ErrorMessage ?? "Sin respuesta del motor de datos");
                }

                var expedienteState = expedienteResult.Data.FirstOrDefault();
                if (expedienteState == null)
                {
                    hasMissingExpediente = true;
                    continue;
                }

                if (!expedienteState.EstadoExpediente.HasValue || expedienteState.EstadoExpediente.Value != 1)
                {
                    return new StorageDeleteExpedienteRestrictionState
                    {
                        HasProduccionRecord = true,
                        ProduccionRecordId = produccionRecordId.Value,
                        HasExpedienteLink = true,
                        IdExpediente = expedienteId,
                        EstadoExpediente = expedienteState.EstadoExpediente,
                        IsExpedienteClosed = true,
                        HasMissingExpediente = hasMissingExpediente
                    };
                }
            }

            return new StorageDeleteExpedienteRestrictionState
            {
                HasProduccionRecord = true,
                ProduccionRecordId = produccionRecordId.Value,
                HasExpedienteLink = true,
                IdExpediente = expedienteIds.FirstOrDefault(),
                EstadoExpediente = 1,
                IsExpedienteClosed = false,
                HasMissingExpediente = hasMissingExpediente
            };
        }

        public async Task<bool> HasMasterDeleteByGabineteAsync(long usuarioId, string nombreGabinete, string defaultDbAlias)
        {
            if (usuarioId <= 0)
            {
                throw new ArgumentException("UsuarioId invalido", nameof(usuarioId));
            }

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var gabinete = nombreGabinete.Trim();
            if (!SqlIdentifierRegex.IsMatch(gabinete))
            {
                throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteMasterDeleteRow>(
                new QueryOptions
                {
                    TableName = "permisos_usuarios_gabinetes",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "MASTER_ELIMINAR_REGISTRO AS MasterEliminarRegistro"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["USUARIOS_DA_Clave_Usuario"] = usuarioId,
                        ["NOMBRE_GABINETE"] = gabinete
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            var data = result.Data.FirstOrDefault();
            return data != null && data.MasterEliminarRegistro == 1;
        }

        public async Task<StorageGabineteDeletePermission?> GetGroupGabineteDeletePermissionAsync(
            int idGrupoDocuarchi,
            string nombreGabinete,
            string defaultDbAlias)
        {
            if (idGrupoDocuarchi <= 0)
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var gabinete = nombreGabinete.Trim();
            if (!SqlIdentifierRegex.IsMatch(gabinete))
            {
                throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteGabinetePermissionRow>(
                new QueryOptions
                {
                    TableName = "permisos_grupos_gabinetes",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "ELIMINAR_REGISTRO AS EliminarRegistro",
                        "MASTER_ELIMINAR_REGISTRO AS MasterEliminarRegistro"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["GRUPOS_DA_Clave_Grupo"] = idGrupoDocuarchi,
                        ["NOMBRE_GABINETE"] = gabinete
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            var row = result.Data.FirstOrDefault();
            if (row == null)
            {
                return null;
            }

            return new StorageGabineteDeletePermission
            {
                HasRow = true,
                EliminarRegistro = row.EliminarRegistro == 1,
                MasterEliminarRegistro = row.MasterEliminarRegistro == 1,
                Source = "GROUP"
            };
        }

        public async Task<StorageGabineteDeletePermission?> GetUserGabineteDeletePermissionAsync(
            long idUsuarioDa,
            string nombreGabinete,
            string defaultDbAlias)
        {
            if (idUsuarioDa <= 0)
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var gabinete = nombreGabinete.Trim();
            if (!SqlIdentifierRegex.IsMatch(gabinete))
            {
                throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteGabinetePermissionRow>(
                new QueryOptions
                {
                    TableName = "permisos_usuarios_gabinetes",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "ELIMINAR_REGISTRO AS EliminarRegistro",
                        "MASTER_ELIMINAR_REGISTRO AS MasterEliminarRegistro"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["USUARIOS_DA_Clave_Usuario"] = idUsuarioDa,
                        ["NOMBRE_GABINETE"] = gabinete
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            var row = result.Data.FirstOrDefault();
            if (row == null)
            {
                return null;
            }

            return new StorageGabineteDeletePermission
            {
                HasRow = true,
                EliminarRegistro = row.EliminarRegistro == 1,
                MasterEliminarRegistro = row.MasterEliminarRegistro == 1,
                Source = "USER"
            };
        }

        public async Task<long?> GetInventarioIdByDocumentAsync(string nombreGabinete, long idAlmacen, string defaultDbAlias)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var gabinete = nombreGabinete.Trim();
            if (!SqlIdentifierRegex.IsMatch(gabinete))
            {
                throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteInventarioRow>(
                new QueryOptions
                {
                    TableName = gabinete,
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "ID_INVENTARIO_DOCUMENTAL AS IdInventarioDocumental"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID"] = idAlmacen
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            return result.Data.FirstOrDefault()?.IdInventarioDocumental;
        }

        public async Task<string?> GetRadicadoByInventarioIdAsync(long idInventario, string defaultDbAlias)
        {
            if (idInventario <= 0)
            {
                throw new ArgumentException("IdInventario invalido", nameof(idInventario));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteRadicadoRow>(
                new QueryOptions
                {
                    TableName = "registro_producion_documental",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "RADICADO_DOCUMENTO AS RadicadoDocumento"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_REGISTRO_PRODUCION_DOCUMENTAL"] = idInventario
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            return result.Data.FirstOrDefault()?.RadicadoDocumento;
        }

        public async Task<string?> GetGabineteOwnerByIdAsync(string nombreGabinete, long idAlmacen, string defaultDbAlias)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var gabinete = nombreGabinete.Trim();
            if (!SqlIdentifierRegex.IsMatch(gabinete))
            {
                throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteGabineteOwnerRow>(
                new QueryOptions
                {
                    TableName = gabinete,
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "`USER` AS UsuarioPropietarioGabinete"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID"] = idAlmacen
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            return result.Data.FirstOrDefault()?.UsuarioPropietarioGabinete;
        }

        public async Task<long?> GetSharedDocumentRecordIdByImageAndGabineteAsync(long idAlmacen, string nombreGabinete, string defaultDbAlias)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var gabinete = nombreGabinete.Trim();
            if (!SqlIdentifierRegex.IsMatch(gabinete))
            {
                throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteSharedRelationRow>(
                new QueryOptions
                {
                    TableName = "ra_cd_doumentos_gabinete_compartidos",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "RA_CD_DOCUMENTOS_COMPARTIDOS_ID_RA_CD_DOCUMENTOS_COMPARTIDOS AS SharedRecordId"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_IMAGEN"] = idAlmacen,
                        ["NOMBRE_GABINETE"] = gabinete
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            return result.Data.FirstOrDefault()?.SharedRecordId;
        }

        public async Task<bool> ExistsSharedDocumentRecordAsync(long idRegistroDocumentoCompartido, string defaultDbAlias)
        {
            if (idRegistroDocumentoCompartido <= 0)
            {
                throw new ArgumentException("IdRegistroDocumentoCompartido invalido", nameof(idRegistroDocumentoCompartido));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteSharedRecordRow>(
                new QueryOptions
                {
                    TableName = "ra_cd_documentos_compartidos",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "ID_RA_CD_DOCUMENTOS_COMPARTIDOS AS IdSharedRecord"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_RA_CD_DOCUMENTOS_COMPARTIDOS"] = idRegistroDocumentoCompartido
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            return result.Data.Any();
        }

        public async Task<long?> GetProduccionRecordIdByDocumentoGabineteAsync(long idAlmacen, string nombreGabinete, string defaultDbAlias)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var gabinete = nombreGabinete.Trim();
            if (!SqlIdentifierRegex.IsMatch(gabinete))
            {
                throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteProduccionRecordRow>(
                new QueryOptions
                {
                    TableName = "registro_producion_documental",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "ID_REGISTRO_PRODUCION_DOCUMENTAL AS IdRegistroProduccionDocumental"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_DOCUMENTO_DOCUARCHI_ALMACEN"] = idAlmacen,
                        ["NOMBRE_GABINETE"] = gabinete
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            return result.Data.FirstOrDefault()?.IdRegistroProduccionDocumental;
        }

        public async Task<string?> GetRadicadoByProduccionRecordIdAsync(long idRegistroProduccionDocumental, string defaultDbAlias)
        {
            if (idRegistroProduccionDocumental <= 0)
            {
                throw new ArgumentException("IdRegistroProduccionDocumental invalido", nameof(idRegistroProduccionDocumental));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var result = await _engine.GetAllAsync<StorageDeleteProduccionRadicadoRow>(
                new QueryOptions
                {
                    TableName = "ra_pro_relacion_rad_interno",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Columns =
                    [
                        "RADICADO AS Radicado"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["registro_producion_documental_ID_REGISTRO_PRODUCION_DOCUMENTAL"] = idRegistroProduccionDocumental
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
            }

            return result.Data.FirstOrDefault()?.Radicado;
        }
    }

    public sealed class StorageDeleteLookupModel
    {
        public string NombreGabinete { get; set; } = string.Empty;
        public string? UsuarioPropietario { get; set; }
        public int IdTareaWorkflow { get; set; }
        public int IdRutaWorkflow { get; set; }
        public string? LastOperation { get; set; }
    }

    public sealed class StorageDeleteSignedVersionRow
    {
        public long IdRegistro { get; set; }
    }

    public sealed class StorageDeleteExpedienteRow
    {
        public long IdCertIndiceExpediente { get; set; }
    }

    public sealed class StorageDeleteExpedienteLinkRow
    {
        public int IdExpediente { get; set; }
    }

    public sealed class StorageDeleteExpedienteStateRow
    {
        public int? EstadoExpediente { get; set; }
    }

    public sealed class StorageDeleteExpedienteRestrictionState
    {
        public bool HasProduccionRecord { get; init; }
        public long ProduccionRecordId { get; init; }
        public bool HasExpedienteLink { get; init; }
        public long IdExpediente { get; init; }
        public int? EstadoExpediente { get; init; }
        public bool IsExpedienteClosed { get; init; }
        public bool HasMissingExpediente { get; init; }

        public static StorageDeleteExpedienteRestrictionState Empty()
        {
            return new StorageDeleteExpedienteRestrictionState
            {
                HasProduccionRecord = false,
                ProduccionRecordId = 0,
                HasExpedienteLink = false,
                IdExpediente = 0,
                EstadoExpediente = null,
                IsExpedienteClosed = false,
                HasMissingExpediente = false
            };
        }
    }

    public sealed class System1GabineteRow
    {
        public long IdGabinete { get; set; }
    }

    public sealed class StorageDeleteMasterDeleteRow
    {
        public int MasterEliminarRegistro { get; set; }
    }

    public sealed class StorageDeleteInventarioRow
    {
        public long? IdInventarioDocumental { get; set; }
    }

    public sealed class StorageDeleteRadicadoRow
    {
        public string? RadicadoDocumento { get; set; }
    }

    public sealed class StorageDeleteGabineteOwnerRow
    {
        public string? UsuarioPropietarioGabinete { get; set; }
    }

    public sealed class StorageDeleteGabinetePermissionRow
    {
        public int EliminarRegistro { get; set; }
        public int MasterEliminarRegistro { get; set; }
    }

    public sealed class StorageDeleteSharedRelationRow
    {
        public long? SharedRecordId { get; set; }
    }

    public sealed class StorageDeleteSharedRecordRow
    {
        public long IdSharedRecord { get; set; }
    }

    public sealed class StorageDeleteProduccionRecordRow
    {
        public long? IdRegistroProduccionDocumental { get; set; }
    }

    public sealed class StorageDeleteProduccionRadicadoRow
    {
        public string? Radicado { get; set; }
    }
}
