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

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.SystemStorage
{
    public interface ISystemStorageRepository
    {
        Task<SystemStorageRow?> LockByGabineteAsync(
            string nombreGabinete,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateReservationAsync(
            string nombreGabinete,
            StorageIdentityReservationResult reservation,
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class SystemStorageRepository : ISystemStorageRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public SystemStorageRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }
        /// <summary>
        /// Locks the system storage configuration for the specified cabinet.
        /// Bloque el almacenamiento del sistema para el gabinete especificado, evitando que otros procesos puedan modificarlo hasta que se complete la transacción.
        /// 
        /// </summary>
        /// <param name="nombreGabinete"></param>
        /// <param name="connection"></param>
        /// <param name="transaction"></param>
        /// <returns>SystemStorageRow? retorna la fila de almacenamiento del sistema bloqueada o null si no se encontró </returns>
        /// <exception cref="StorageTransactionException"></exception>
        public async Task<SystemStorageRow?> LockByGabineteAsync(
            string nombreGabinete,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            var options = new QueryOptions
            {
                TableName = "system1",
                DefaultAlias = string.Empty,
                Columns =
                [
                    "disco AS Disco",
                    "proxid AS ProxId",
                    "tamdisc AS TamDisc",
                    "numcarp AS NumCarp",
                    "NUMPAG_CARP AS NumPagCarp"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["nombre"] = nombreGabinete
                },
                Limit = 1,
                LockMode = QueryLockMode.ForUpdate
            };

            var result = await _dapperCrudEngine.GetAllBeginTransAsync<SystemStorageRow>(
                options,
                connection,
                transaction,
                false);

            if (!result.Success)
            {
                throw new StorageTransactionException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<int> UpdateReservationAsync(
            string nombreGabinete,
            StorageIdentityReservationResult reservation,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            var options = new QueryOptions
            {
                TableName = "system1",
                DefaultAlias = string.Empty,
                Filters = new Dictionary<string, object>
                {
                    ["nombre"] = nombreGabinete,
                    ["proxid"] = reservation.PreviousProxId
                },
                UpdateValues = new Dictionary<string, object?>
                {
                    ["proxid"] = reservation.NewProxId,
                    ["numcarp"] = reservation.NewFolder,
                    ["NUMPAG_CARP"] = reservation.NewFolderPages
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
    }
}
