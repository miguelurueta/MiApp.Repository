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

        Task<int> UpdateDiskUsageAsync(
            string nombreGabinete,
            int disco,
            int nuevoNumeroImagenes,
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

        public StorageDeleteWriteRepository(
            IDapperCrudEngine engine,
            ILogDocuarchiRepository logDocuarchiRepository)
        {
            _engine = engine;
            _logDocuarchiRepository = logDocuarchiRepository;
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
                        "NUMERO_IMAGENES AS NumeroImagenes"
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
                DescOp = "ELIMINACION DOCUMENTO STORAGEENGINEV2",
                UserOper = context.UsuarioId.ToString(CultureInfo.InvariantCulture),
                DateTrans = now.Date,
                RutDocu = $"{lockedDocument.Disco}/{lockedDocument.Carpeta}/{lockedDocument.IdAlmacen}",
                Gabinete = snapshot.NombreGabinete,
                Campos = $"ID={lockedDocument.IdAlmacen};DISC={lockedDocument.Disco};IDEX={lockedDocument.Carpeta};PAG={lockedDocument.Paginas}",
                IpTrans = string.IsNullOrWhiteSpace(context.IpAddress) ? "0.0.0.0" : context.IpAddress.Trim(),
                HoraRegistro = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                ModuloRegistro = string.IsNullOrWhiteSpace(context.SourceModule) ? "DOCUARCHI" : context.SourceModule.Trim(),
                UserPropietario = string.IsNullOrWhiteSpace(lockedDocument.UsuarioPropietarioGabinete)
                    ? snapshot.UsuarioPropietario
                    : lockedDocument.UsuarioPropietarioGabinete.Trim(),
                IdTareaWorkflow = snapshot.IdTareaWorkflow,
                IdRutaWorkflow = snapshot.IdRutaWorkflow,
                TipologiaDocumental = snapshot.TipoDocumentoEstado.ToString(CultureInfo.InvariantCulture)
            };

            return _logDocuarchiRepository.InsertBeginTransAsync(
                entry,
                connection,
                transaction,
                "StorageDeleteWriteRepository");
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
    }
}
