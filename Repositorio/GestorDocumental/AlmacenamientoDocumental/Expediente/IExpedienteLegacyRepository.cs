using System.Data;
using Microsoft.Extensions.Logging;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Expediente;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Exceptions;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Expediente
{
    public interface IExpedienteLegacyRepository
    {
        Task<ExpedienteLegacyInfoModel?> LockByIdAsync(
            int idExpediente,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateFoliosElectronicosAsync(
            int idExpediente,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateFoliosDigitalizadosAsync(
            int idExpediente,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class ExpedienteLegacyRepository : IExpedienteLegacyRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<ExpedienteLegacyRepository> _logger;

        public ExpedienteLegacyRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<ExpedienteLegacyRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
        }

        public async Task<ExpedienteLegacyInfoModel?> LockByIdAsync(
            int idExpediente,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idExpediente <= 0)
            {
                throw new StorageTransactionException("IdExpediente invalido");
            }

            ValidateConnection(connection, transaction);

            var result = await _dapperCrudEngine.GetAllBeginTransAsync<ExpedienteLegacyInfoModel>(
                new QueryOptions
                {
                    TableName = "expediente_archivo",
                    DefaultAlias = string.Empty,
                    Columns =
                    [
                        "ID_EXPEDIENTE AS IdExpediente",
                        "ESTADO_EXPEDIENTE AS EstadoExpediente",
                        "estado_expediente_electronico AS EstadoExpedienteElectronico",
                        "NUMERO_DIGITALIZADO_CONTENIDO AS NumeroDigitalizadoContenido",
                        "NUMERO_ELECTRONICO_CONTENIDO AS NumeroElectronicoContenido",
                        "ORDEN_INDICE AS OrdenIndice",
                        "ULTIMA_PAGINA_INDICE AS UltimaPaginaIndice"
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

            if (!result.Success)
            {
                throw new StorageTransactionException(result.ErrorMessage);
            }

            var expediente = result.Data.FirstOrDefault();
            if (expediente != null)
            {
                _logger.LogInformation(
                    "expediente legacy lock OK idExpediente={IdExpediente} estado={Estado} estadoElectronico={EstadoElectronico}",
                    expediente.IdExpediente,
                    expediente.EstadoExpediente,
                    expediente.EstadoExpedienteElectronico);
            }

            return expediente;
        }

        public async Task<int> UpdateFoliosElectronicosAsync(
            int idExpediente,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            return await UpdateFoliosAsync(
                idExpediente,
                "NUMERO_ELECTRONICO_CONTENIDO",
                numeroAnterior,
                nuevoTotal,
                connection,
                transaction);
        }

        public async Task<int> UpdateFoliosDigitalizadosAsync(
            int idExpediente,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            return await UpdateFoliosAsync(
                idExpediente,
                "NUMERO_DIGITALIZADO_CONTENIDO",
                numeroAnterior,
                nuevoTotal,
                connection,
                transaction);
        }

        private async Task<int> UpdateFoliosAsync(
            int idExpediente,
            string columna,
            int numeroAnterior,
            int nuevoTotal,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idExpediente <= 0)
            {
                throw new StorageTransactionException("IdExpediente invalido");
            }

            ValidateConnection(connection, transaction);

            var result = await _dapperCrudEngine.UpdateBeginTransAsync(
                new QueryOptions
                {
                    TableName = "expediente_archivo",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_EXPEDIENTE"] = idExpediente,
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

