using System.Data;
using Microsoft.Extensions.Logging;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Expediente;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Exceptions;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Expediente
{
    public interface IUnidadConservacionLegacyRepository
    {
        Task<UnidadConservacionLegacyInfoModel?> LockByIdAsync(
            int idUnidadConservacion,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateFoliosElectronicosAsync(
            int idUnidadConservacion,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateFoliosDigitalizadosAsync(
            int idUnidadConservacion,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class UnidadConservacionLegacyRepository : IUnidadConservacionLegacyRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<UnidadConservacionLegacyRepository> _logger;

        public UnidadConservacionLegacyRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<UnidadConservacionLegacyRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
        }

        public async Task<UnidadConservacionLegacyInfoModel?> LockByIdAsync(
            int idUnidadConservacion,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idUnidadConservacion <= 0)
            {
                throw new StorageTransactionException("IdUnidadConservacion invalido");
            }

            ValidateConnection(connection, transaction);

            var result = await _dapperCrudEngine.GetAllBeginTransAsync<UnidadConservacionLegacyInfoModel>(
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

            if (!result.Success)
            {
                throw new StorageTransactionException(result.ErrorMessage);
            }

            var unidad = result.Data.FirstOrDefault();
            if (unidad != null)
            {
                _logger.LogInformation(
                    "unidad legacy lock OK idUnidad={IdUnidad} numDigital={NumDigital} numElectronico={NumElectronico}",
                    unidad.IdUnidadConservacion,
                    unidad.NumeroDigitalizadoContenido,
                    unidad.NumeroElectronicoContenido);
            }

            return unidad;
        }

        public async Task<int> UpdateFoliosElectronicosAsync(
            int idUnidadConservacion,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            return await UpdateFoliosAsync(
                idUnidadConservacion,
                "NUMERO_ELECTRONICO_CONTENIDO",
                numeroAnterior,
                nuevoTotal,
                connection,
                transaction);
        }

        public async Task<int> UpdateFoliosDigitalizadosAsync(
            int idUnidadConservacion,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            return await UpdateFoliosAsync(
                idUnidadConservacion,
                "NUMERO_DIGITALIZADO_CONTENIDO",
                numeroAnterior,
                nuevoTotal,
                connection,
                transaction);
        }

        private async Task<int> UpdateFoliosAsync(
            int idUnidadConservacion,
            string columna,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idUnidadConservacion <= 0)
            {
                throw new StorageTransactionException("IdUnidadConservacion invalido");
            }

            ValidateConnection(connection, transaction);

            var result = await _dapperCrudEngine.UpdateBeginTransAsync(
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
                "StorageTransactionCoordinator");

            if (!result.Success)
            {
                throw new StorageTransactionException(result.ErrorMessage);
            }

            return result.TotalRecords ?? 0;
        }

        private static void ValidateConnection(IDbConnection connection, IDbTransaction transaction)
        {
            if (connection == null)
            {
                throw new StorageTransactionException("Connection requerida");
            }

            if (transaction == null)
            {
                throw new StorageTransactionException("Transaction requerida");
            }

            if (connection.State != ConnectionState.Open)
            {
                throw new StorageTransactionException("Connection no esta abierta");
            }
        }
    }
}

