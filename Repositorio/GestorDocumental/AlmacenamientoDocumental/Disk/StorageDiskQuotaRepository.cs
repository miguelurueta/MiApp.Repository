using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Physical;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Metadata;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Inventario;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Expediente;
using System.Data;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.AnexosRespuesta;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Compensation;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Core;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.DiskQuota;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Gabinete;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Identity;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.IndiceElectronico;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Naming;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Options;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Preindex;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Validation;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Workflow;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Xml;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Exceptions;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Disk
{
    public interface IStorageDiskQuotaRepository
    {
        Task<DiskQuotaStatusModel?> LockDiskStatusAsync(
            string nombreGabinete,
            int disco,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateDiskUsageAsync(
            DiskQuotaUpdateModel model,
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class StorageDiskQuotaRepository : IStorageDiskQuotaRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public StorageDiskQuotaRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<DiskQuotaStatusModel?> LockDiskStatusAsync(
            string nombreGabinete,
            int disco,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            var result = await ExecuteLockDiskStatusQueryAsync(
                nombreGabinete,
                disco,
                connection,
                transaction);

            if (!result.Success)
            {
                throw new StorageTransactionException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<int> UpdateDiskUsageAsync(
            DiskQuotaUpdateModel model,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            var options = new QueryOptions
            {
                TableName = "disco_detalle",
                DefaultAlias = string.Empty,
                Filters = new Dictionary<string, object>
                {
                    ["disco"] = model.Disco,
                    ["gabinete"] = model.NombreGabinete
                },
                UpdateValues = new Dictionary<string, object?>
                {
                    ["NUMERO_IMAGENES"] = model.NuevoNumeroImagenes,
                    ["NUMPAG_CARP"] = model.NuevoNumPagCarp
                }
            };

            var result = await _dapperCrudEngine.UpdateBeginTransAsync(
                options,
                connection,
                transaction,
                "StorageIdentityAllocator");

            if (!result.Success)
            {
                throw new StorageTransactionException(result.ErrorMessage);
            }

            return result.TotalRecords ?? 0;
        }

        private async Task<QueryResult<DiskQuotaStatusModel>> ExecuteLockDiskStatusQueryAsync(
            string nombreGabinete,
            int disco,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            var options = new QueryOptions
            {
                TableName = "disco_detalle",
                DefaultAlias = string.Empty,
                Columns =
                [
                    "disco AS Disco",
                    "gabinete AS NombreGabinete",
                    "NUMERO_IMAGENES AS NumeroImagenes",
                    "CASE WHEN NUMERO_IMAGENES IS NULL THEN 1 ELSE 0 END AS NumeroImagenesIsNull",
                    "NUMPAG_CARP AS NumPagCarp"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["disco"] = disco,
                    ["gabinete"] = nombreGabinete
                },
                Limit = 1,
                LockMode = QueryLockMode.ForUpdate
            };

            return await _dapperCrudEngine.GetAllBeginTransAsync<DiskQuotaStatusModel>(
                options,
                connection,
                transaction,
                false);
        }
    }
}
