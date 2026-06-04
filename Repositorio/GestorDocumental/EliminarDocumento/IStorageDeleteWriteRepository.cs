using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using MiApp.Models.Models.GestorDocumental.Common.Audit;
using MiApp.Models.Models.GestorDocumental.EliminarDocumento;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.GestorDocumental.Common.Audit;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestorDocumental.EliminarDocumento
{
    public interface IStorageDeleteWriteRepository
    {
        Task<StorageDeleteLockedDocumentRow?> LockDocumentAsync(
            StorageDeleteSnapshot snapshot,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<StorageDeleteLockedDiskRow?> LockDiskAsync(
            string nombreGabinete,
            int disco,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> DeleteDocumentAsync(
            string nombreGabinete,
            long idAlmacen,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<IReadOnlyCollection<StorageDeleteAnexoRespuestaRow>> ResolveAnexosRespuestaByDocumentoAsync(
            string nombreGabinete,
            long idAlmacen,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> DeleteAnexosRespuestaByDocumentoAsync(
            string nombreGabinete,
            long idAlmacen,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateDiskUsageAsync(
            string nombreGabinete,
            int disco,
            int nuevoNumeroImagenes,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateDiskFolderPagesAsync(
            string nombreGabinete,
            int disco,
            int nuevoNumPagCarp,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<StorageDeleteInventarioLinkRow?> ResolveInventarioLinkAsync(
            long idRegistroProduccionDocumental,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> DeleteProduccionDocumentalAsync(
            long idRegistroProduccionDocumental,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> DeleteIndiceElectronicoByInventarioAsync(
            long idRegistroProduccionDocumental,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<StorageDeleteLockedExpedienteRow?> LockExpedienteAsync(
            int idExpediente,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateExpedienteIndiceAfterDeleteAsync(
            StorageDeleteLockedExpedienteRow expediente,
            int nuevoOrdenIndice,
            int nuevaUltimaPaginaIndice,
            int nuevoNumeroFoliosContenidos,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateExpedienteFoliosElectronicosAsync(
            int idExpediente,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<StorageDeleteLockedUnidadRow?> LockUnidadConservacionAsync(
            int idUnidadConservacion,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateUnidadFoliosDigitalizadosAsync(
            int idUnidadConservacion,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateUnidadFoliosElectronicosAsync(
            int idUnidadConservacion,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> InsertDeleteLogAsync(
            StorageDeleteSnapshot snapshot,
            StorageDeleteRestrictionContext context,
            StorageDeleteLockedDocumentRow lockedDocument,
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class StorageDeleteWriteRepository : IStorageDeleteWriteRepository
    {
        private static readonly Regex SqlIdentifierRegex = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _engine;
        private readonly ILogDocuarchiRepository _logDocuarchiRepository;
        private readonly ILogger<StorageDeleteWriteRepository>? _logger;

        public StorageDeleteWriteRepository(
            IDapperCrudEngine engine,
            ILogDocuarchiRepository logDocuarchiRepository,
            ILogger<StorageDeleteWriteRepository>? logger = null)
        {
            _engine = engine;
            _logDocuarchiRepository = logDocuarchiRepository;
            _logger = logger;
        }

        public async Task<StorageDeleteLockedDocumentRow?> LockDocumentAsync(
            StorageDeleteSnapshot snapshot,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            ValidateConnection(connection, transaction);
            var gabinete = NormalizeGabinete(snapshot.NombreGabinete);

            var result = await _engine.GetAllBeginTransAsync<StorageDeleteLockedDocumentRow>(
                new QueryOptions
                {
                    TableName = gabinete,
                    DefaultAlias = string.Empty,
                    Columns =
                    [
                        "ID AS IdAlmacen",
                        "DISC AS Disco",
                        "IDEX AS Carpeta",
                        "PAG AS Paginas",
                        "`USER` AS UsuarioPropietarioGabinete"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID"] = snapshot.IdAlmacen
                    },
                    Limit = 1,
                    LockMode = QueryLockMode.ForUpdate
                },
                connection,
                transaction,
                false);

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible lockear documento");
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<StorageDeleteLockedDiskRow?> LockDiskAsync(
            string nombreGabinete,
            int disco,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            ValidateConnection(connection, transaction);
            var gabinete = NormalizeGabinete(nombreGabinete);

            var result = await _engine.GetAllBeginTransAsync<StorageDeleteLockedDiskRow>(
                new QueryOptions
                {
                    TableName = "disco_detalle",
                    DefaultAlias = string.Empty,
                    Columns =
                    [
                        "DISCO AS Disco",
                        "GABINETE AS NombreGabinete",
                        "NUMERO_IMAGENES AS NumeroImagenes",
                        "NUMPAG_CARP AS NumPagCarp"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["disco"] = disco,
                        ["gabinete"] = gabinete
                    },
                    Limit = 1,
                    LockMode = QueryLockMode.ForUpdate
                },
                connection,
                transaction,
                false);

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible lockear disco_detalle");
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<int> DeleteDocumentAsync(
            string nombreGabinete,
            long idAlmacen,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            ValidateConnection(connection, transaction);
            var gabinete = NormalizeGabinete(nombreGabinete);

            var result = await _engine.DeleteBeginTransAsync<object>(
                new QueryOptions
                {
                    TableName = gabinete,
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["ID"] = idAlmacen
                    }
                },
                connection,
                transaction);

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible eliminar documento en gabinete");
            }

            return result.TotalRecords ?? 0;
        }

        public async Task<IReadOnlyCollection<StorageDeleteAnexoRespuestaRow>> ResolveAnexosRespuestaByDocumentoAsync(
            string nombreGabinete,
            long idAlmacen,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            ValidateConnection(connection, transaction);
            var gabinete = NormalizeGabinete(nombreGabinete);

            try
            {
                var result = await _engine.GetAllBeginTransAsync<StorageDeleteAnexoRespuestaRow>(
                    new QueryOptions
                    {
                        TableName = "ra_anexos_respuesta",
                        DefaultAlias = string.Empty,
                        Columns =
                        [
                            "id_anexo_respuesta AS IdAnexoRespuesta",
                            "ra_respuesta_radicado_ID_RESPUESTA_RADICADO AS IdRespuestaRadicado",
                            "id_imagen_gabinete AS IdImagenGabinete",
                            "nombre_gabinete AS NombreGabinete",
                            "nombre_archivo AS NombreArchivo"
                        ],
                        Filters = new Dictionary<string, object>
                        {
                            ["id_imagen_gabinete"] = idAlmacen,
                            ["nombre_gabinete"] = gabinete
                        },
                        LockMode = QueryLockMode.ForUpdate
                    },
                    connection,
                    transaction,
                    false);

                if (result == null || !result.Success)
                {
                    throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible resolver anexos de respuesta");
                }

                return result.Data.ToArray();
            }
            catch (Exception ex)
            {
                _logger?.LogError(
                    ex,
                    "Error resolviendo anexos respuesta para delete idAlmacen={IdAlmacen} nombreGabinete={NombreGabinete}",
                    idAlmacen,
                    gabinete);
                throw new InvalidOperationException("No fue posible resolver anexos de respuesta", ex);
            }
        }

        public async Task<int> DeleteAnexosRespuestaByDocumentoAsync(
            string nombreGabinete,
            long idAlmacen,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            ValidateConnection(connection, transaction);
            var gabinete = NormalizeGabinete(nombreGabinete);

            try
            {
                var result = await _engine.DeleteBeginTransAsync<object>(
                    new QueryOptions
                    {
                        TableName = "ra_anexos_respuesta",
                        DefaultAlias = string.Empty,
                        Filters = new Dictionary<string, object>
                        {
                            ["id_imagen_gabinete"] = idAlmacen,
                            ["nombre_gabinete"] = gabinete
                        }
                    },
                    connection,
                    transaction);

                if (result == null || !result.Success)
                {
                    throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible eliminar anexos de respuesta");
                }

                return result.TotalRecords ?? 0;
            }
            catch (Exception ex)
            {
                _logger?.LogError(
                    ex,
                    "Error eliminando anexos respuesta para delete idAlmacen={IdAlmacen} nombreGabinete={NombreGabinete}",
                    idAlmacen,
                    gabinete);
                throw new InvalidOperationException("No fue posible eliminar anexos de respuesta", ex);
            }
        }

        public async Task<int> UpdateDiskUsageAsync(
            string nombreGabinete,
            int disco,
            int nuevoNumeroImagenes,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            ValidateConnection(connection, transaction);
            var gabinete = NormalizeGabinete(nombreGabinete);

            var result = await _engine.UpdateBeginTransAsync(
                new QueryOptions
                {
                    TableName = "disco_detalle",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["disco"] = disco,
                        ["gabinete"] = gabinete
                    },
                    UpdateValues = new Dictionary<string, object?>
                    {
                        ["NUMERO_IMAGENES"] = nuevoNumeroImagenes
                    }
                },
                connection,
                transaction,
                "StorageDeleteWriteRepository");

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible actualizar disco_detalle");
            }

            return result.TotalRecords ?? 0;
        }

        public async Task<int> UpdateDiskFolderPagesAsync(
            string nombreGabinete,
            int disco,
            int nuevoNumPagCarp,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            ValidateConnection(connection, transaction);
            var gabinete = NormalizeGabinete(nombreGabinete);

            var result = await _engine.UpdateBeginTransAsync(
                new QueryOptions
                {
                    TableName = "disco_detalle",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["disco"] = disco,
                        ["gabinete"] = gabinete
                    },
                    UpdateValues = new Dictionary<string, object?>
                    {
                        ["NUMPAG_CARP"] = nuevoNumPagCarp
                    }
                },
                connection,
                transaction,
                "StorageDeleteWriteRepository");

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible actualizar NUMPAG_CARP");
            }

            return result.TotalRecords ?? 0;
        }

        public async Task<StorageDeleteInventarioLinkRow?> ResolveInventarioLinkAsync(
            long idRegistroProduccionDocumental,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idRegistroProduccionDocumental <= 0)
            {
                throw new ArgumentException("IdRegistroProduccionDocumental invalido", nameof(idRegistroProduccionDocumental));
            }

            ValidateConnection(connection, transaction);

            var result = await _engine.GetAllBeginTransAsync<StorageDeleteInventarioLinkRow>(
                new QueryOptions
                {
                    TableName = "registro_producion_documental",
                    DefaultAlias = string.Empty,
                    Columns =
                    [
                        "ID_REGISTRO_PRODUCION_DOCUMENTAL AS IdRegistroProduccionDocumental",
                        "EXPEDIENTE_ARCHIVO_ID_EXPEDIENTE AS IdExpediente",
                        "ID_UNIDAD_CONSERVACION AS IdUnidadConservacion",
                        "ID_TIPO_UNIDAD_DOCUMENTAL AS IdTipoUnidadDocumental",
                        "ID_TIPO_UNIDAD_CONSERVACION AS IdTipoUnidadConservacion",
                        "NUMERO_FOLIOS AS NumeroFolios",
                        "ID_TIPO_DOCUMENTO AS IdTipoDocumento",
                        "DESCRIPCION_TIPO_DOCUMENTO AS DescripcionTipoDocumento"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_REGISTRO_PRODUCION_DOCUMENTAL"] = idRegistroProduccionDocumental
                    },
                    Limit = 1,
                    LockMode = QueryLockMode.ForUpdate
                },
                connection,
                transaction,
                false);

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible resolver vínculo inventario");
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<int> DeleteProduccionDocumentalAsync(
            long idRegistroProduccionDocumental,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idRegistroProduccionDocumental <= 0)
            {
                throw new ArgumentException("IdRegistroProduccionDocumental invalido", nameof(idRegistroProduccionDocumental));
            }

            ValidateConnection(connection, transaction);

            var result = await _engine.DeleteBeginTransAsync<object>(
                new QueryOptions
                {
                    TableName = "registro_producion_documental",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_REGISTRO_PRODUCION_DOCUMENTAL"] = idRegistroProduccionDocumental
                    }
                },
                connection,
                transaction);

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible eliminar registro de produccion documental");
            }

            return result.TotalRecords ?? 0;
        }

        public async Task<int> DeleteIndiceElectronicoByInventarioAsync(
            long idRegistroProduccionDocumental,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idRegistroProduccionDocumental <= 0)
            {
                throw new ArgumentException("IdRegistroProduccionDocumental invalido", nameof(idRegistroProduccionDocumental));
            }

            ValidateConnection(connection, transaction);

            var result = await _engine.DeleteBeginTransAsync<object>(
                new QueryOptions
                {
                    TableName = "ra_cert_indice_expediente",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["registro_producion_documental_ID_REGISTRO_PRODUCION_DOCUMENTAL"] = idRegistroProduccionDocumental
                    }
                },
                connection,
                transaction);

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible limpiar índice electrónico");
            }

            return result.TotalRecords ?? 0;
        }

        public async Task<StorageDeleteLockedExpedienteRow?> LockExpedienteAsync(
            int idExpediente,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idExpediente <= 0)
            {
                throw new ArgumentException("IdExpediente invalido", nameof(idExpediente));
            }

            ValidateConnection(connection, transaction);

            var result = await _engine.GetAllBeginTransAsync<StorageDeleteLockedExpedienteRow>(
                new QueryOptions
                {
                    TableName = "expediente_archivo",
                    DefaultAlias = string.Empty,
                    Columns =
                    [
                        "ID_EXPEDIENTE AS IdExpediente",
                        "UNIDAD_CONSERVACION_ID_UNIDAD_CONSERVACION AS IdUnidadConservacion",
                        "NUMERO_FOLIOS_CONTENIDOS AS NumeroFoliosContenidos",
                        "ORDEN_INDICE AS OrdenIndice",
                        "ULTIMA_PAGINA_INDICE AS UltimaPaginaIndice",
                        "NUMERO_ELECTRONICO_CONTENIDO AS NumeroElectronicoContenido"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_EXPEDIENTE"] = idExpediente
                    },
                    Limit = 1,
                    LockMode = QueryLockMode.ForUpdate
                },
                connection,
                transaction,
                false);

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible lockear expediente");
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<int> UpdateExpedienteIndiceAfterDeleteAsync(
            StorageDeleteLockedExpedienteRow expediente,
            int nuevoOrdenIndice,
            int nuevaUltimaPaginaIndice,
            int nuevoNumeroFoliosContenidos,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (expediente == null)
            {
                throw new ArgumentNullException(nameof(expediente));
            }

            ValidateConnection(connection, transaction);

            var result = await _engine.UpdateBeginTransAsync(
                new QueryOptions
                {
                    TableName = "expediente_archivo",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_EXPEDIENTE"] = expediente.IdExpediente,
                        ["ORDEN_INDICE"] = expediente.OrdenIndice,
                        ["ULTIMA_PAGINA_INDICE"] = expediente.UltimaPaginaIndice
                    },
                    UpdateValues = new Dictionary<string, object?>
                    {
                        ["ORDEN_INDICE"] = nuevoOrdenIndice,
                        ["ULTIMA_PAGINA_INDICE"] = nuevaUltimaPaginaIndice,
                        ["NUMERO_FOLIOS_CONTENIDOS"] = nuevoNumeroFoliosContenidos
                    }
                },
                connection,
                transaction,
                "StorageDeleteWriteRepository");

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible actualizar índice de expediente");
            }

            return result.TotalRecords ?? 0;
        }

        public async Task<int> UpdateExpedienteFoliosElectronicosAsync(
            int idExpediente,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idExpediente <= 0)
            {
                throw new ArgumentException("IdExpediente invalido", nameof(idExpediente));
            }

            ValidateConnection(connection, transaction);

            var result = await _engine.UpdateBeginTransAsync(
                new QueryOptions
                {
                    TableName = "expediente_archivo",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_EXPEDIENTE"] = idExpediente,
                        ["NUMERO_ELECTRONICO_CONTENIDO"] = numeroAnterior
                    },
                    UpdateValues = new Dictionary<string, object?>
                    {
                        ["NUMERO_ELECTRONICO_CONTENIDO"] = nuevoTotal
                    }
                },
                connection,
                transaction,
                "StorageDeleteWriteRepository");

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible actualizar folios electrónicos de expediente");
            }

            return result.TotalRecords ?? 0;
        }

        public async Task<StorageDeleteLockedUnidadRow?> LockUnidadConservacionAsync(
            int idUnidadConservacion,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idUnidadConservacion <= 0)
            {
                throw new ArgumentException("IdUnidadConservacion invalido", nameof(idUnidadConservacion));
            }

            ValidateConnection(connection, transaction);

            var result = await _engine.GetAllBeginTransAsync<StorageDeleteLockedUnidadRow>(
                new QueryOptions
                {
                    TableName = "unidad_conservacion",
                    DefaultAlias = string.Empty,
                    Columns =
                    [
                        "ID_UNIDAD_CONSERVACION AS IdUnidadConservacion",
                        "NUMERO_DIGITALIZADO_CONTENIDO AS NumeroDigitalizadoContenido",
                        "NUMERO_ELECTRONICO_CONTENIDO AS NumeroElectronicoContenido"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_UNIDAD_CONSERVACION"] = idUnidadConservacion
                    },
                    Limit = 1,
                    LockMode = QueryLockMode.ForUpdate
                },
                connection,
                transaction,
                false);

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible lockear unidad de conservación");
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<int> UpdateUnidadFoliosDigitalizadosAsync(
            int idUnidadConservacion,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            return await UpdateUnidadFoliosAsync(
                idUnidadConservacion,
                "NUMERO_DIGITALIZADO_CONTENIDO",
                numeroAnterior,
                nuevoTotal,
                connection,
                transaction);
        }

        public async Task<int> UpdateUnidadFoliosElectronicosAsync(
            int idUnidadConservacion,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            return await UpdateUnidadFoliosAsync(
                idUnidadConservacion,
                "NUMERO_ELECTRONICO_CONTENIDO",
                numeroAnterior,
                nuevoTotal,
                connection,
                transaction);
        }

        public Task<int> InsertDeleteLogAsync(
            StorageDeleteSnapshot snapshot,
            StorageDeleteRestrictionContext context,
            StorageDeleteLockedDocumentRow lockedDocument,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (lockedDocument == null)
            {
                throw new ArgumentNullException(nameof(lockedDocument));
            }

            ValidateConnection(connection, transaction);

            var now = DateTime.Now;
            var entry = new LogDocuarchiEntryModel
            {
                IdTran = snapshot.IdAlmacen,
                DescOp = "Eliminar",
                UserOper = string.IsNullOrWhiteSpace(context.UsuarioLogin)
                    ? context.UsuarioId.ToString(CultureInfo.InvariantCulture)
                    : context.UsuarioLogin.Trim().ToUpperInvariant(),
                DateTrans = now.Date,
                RutDocu = string.IsNullOrWhiteSpace(context.DeleteAuditRutDocu)
                    ? $"{lockedDocument.Disco}/{lockedDocument.Carpeta}/{lockedDocument.IdAlmacen}"
                    : context.DeleteAuditRutDocu.Trim(),
                Gabinete = snapshot.NombreGabinete.Trim().ToUpperInvariant(),
                Campos = $"ID={lockedDocument.IdAlmacen};DISC={lockedDocument.Disco};IDEX={lockedDocument.Carpeta};PAG={lockedDocument.Paginas}",
                IpTrans = string.IsNullOrWhiteSpace(context.IpAddress) ? "0.0.0.0" : context.IpAddress.Trim(),
                HoraRegistro = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                ModuloRegistro = AuditModuleCatalog.NormalizeOrDefault(
                    context.SourceModule,
                    AuditModuleCatalog.Docuarchi),
                UserPropietario = string.IsNullOrWhiteSpace(lockedDocument.UsuarioPropietarioGabinete)
                    ? snapshot.UsuarioPropietario
                    : lockedDocument.UsuarioPropietarioGabinete.Trim(),
                IdTareaWorkflow = snapshot.IdTareaWorkflow,
                IdRutaWorkflow = snapshot.IdRutaWorkflow,
                TipologiaDocumental = ResolveTipologiaDocumental(snapshot, context)
            };

            return _logDocuarchiRepository.InsertBeginTransAsync(
                entry,
                connection,
                transaction,
                "StorageDeleteWriteRepository");
        }

        private static string? ResolveTipologiaDocumental(
            StorageDeleteSnapshot snapshot,
            StorageDeleteRestrictionContext context)
        {
            if (!string.IsNullOrWhiteSpace(context.DeleteAuditTipologiaDocumental))
            {
                return context.DeleteAuditTipologiaDocumental.Trim();
            }

            if (!string.IsNullOrWhiteSpace(snapshot.TipoDocumento))
            {
                return snapshot.TipoDocumento.Trim();
            }

            return snapshot.TipoDocumentoEstado > 0
                ? snapshot.TipoDocumentoEstado.ToString(CultureInfo.InvariantCulture)
                : null;
        }

        private static string NormalizeGabinete(string nombreGabinete)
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

            return gabinete;
        }

        private static void ValidateConnection(IDbConnection connection, IDbTransaction transaction)
        {
            if (connection == null)
            {
                throw new ArgumentNullException(nameof(connection));
            }

            if (transaction == null)
            {
                throw new ArgumentNullException(nameof(transaction));
            }

            if (connection.State != ConnectionState.Open)
            {
                throw new InvalidOperationException("Connection no está abierta");
            }
        }

        private async Task<int> UpdateUnidadFoliosAsync(
            int idUnidadConservacion,
            string columna,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idUnidadConservacion <= 0)
            {
                throw new ArgumentException("IdUnidadConservacion invalido", nameof(idUnidadConservacion));
            }

            ValidateConnection(connection, transaction);

            var result = await _engine.UpdateBeginTransAsync(
                new QueryOptions
                {
                    TableName = "unidad_conservacion",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_UNIDAD_CONSERVACION"] = idUnidadConservacion,
                        [columna] = numeroAnterior
                    },
                    UpdateValues = new Dictionary<string, object?>
                    {
                        [columna] = nuevoTotal
                    }
                },
                connection,
                transaction,
                "StorageDeleteWriteRepository");

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible actualizar folios de unidad de conservación");
            }

            return result.TotalRecords ?? 0;
        }
    }

    public sealed class StorageDeleteLockedDocumentRow
    {
        public long IdAlmacen { get; set; }
        public int Disco { get; set; }
        public int Carpeta { get; set; }
        public int Paginas { get; set; }
        public string? UsuarioPropietarioGabinete { get; set; }
    }

    public sealed class StorageDeleteLockedDiskRow
    {
        public int Disco { get; set; }
        public string NombreGabinete { get; set; } = string.Empty;
        public int NumeroImagenes { get; set; }
        public int NumPagCarp { get; set; }
    }

    public sealed class StorageDeleteInventarioLinkRow
    {
        public long IdRegistroProduccionDocumental { get; set; }
        public int? IdExpediente { get; set; }
        public int? IdUnidadConservacion { get; set; }
        public int? IdTipoUnidadDocumental { get; set; }
        public int? IdTipoUnidadConservacion { get; set; }
        public int NumeroFolios { get; set; }
        public int? IdTipoDocumento { get; set; }
        public string? DescripcionTipoDocumento { get; set; }
    }

    public sealed class StorageDeleteAnexoRespuestaRow
    {
        public long IdAnexoRespuesta { get; set; }
        public long IdRespuestaRadicado { get; set; }
        public long IdImagenGabinete { get; set; }
        public string NombreGabinete { get; set; } = string.Empty;
        public string? NombreArchivo { get; set; }
    }

    public sealed class StorageDeleteLockedExpedienteRow
    {
        public int IdExpediente { get; set; }
        public int? IdUnidadConservacion { get; set; }
        public int NumeroFoliosContenidos { get; set; }
        public int OrdenIndice { get; set; }
        public int UltimaPaginaIndice { get; set; }
        public int NumeroElectronicoContenido { get; set; }
    }

    public sealed class StorageDeleteLockedUnidadRow
    {
        public int IdUnidadConservacion { get; set; }
        public int NumeroDigitalizadoContenido { get; set; }
        public int NumeroElectronicoContenido { get; set; }
    }
}
