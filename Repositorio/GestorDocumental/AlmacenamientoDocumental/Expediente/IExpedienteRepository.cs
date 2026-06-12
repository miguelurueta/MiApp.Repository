using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Physical;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Metadata;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Inventario;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Expediente;
using System.Data;
using Microsoft.Extensions.Logging;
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

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Expediente
{
    public interface IExpedienteRepository
    {
        Task<ExpedienteInfoModel?> LockExpedienteAsync(
            int idExpediente,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateIndiceAsync(
            ExpedienteInfoModel expediente,
            IndiceElectronicoCalculationResult calculation,
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class ExpedienteRepository : IExpedienteRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<ExpedienteRepository> _logger;

        public ExpedienteRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<ExpedienteRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
        }

        public async Task<ExpedienteInfoModel?> LockExpedienteAsync(
            int idExpediente,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idExpediente <= 0)
            {
                throw new StorageTransactionException("IdExpediente inválido");
            }

            ValidateConnection(connection, transaction);

            var result = await _dapperCrudEngine.GetAllBeginTransAsync<ExpedienteInfoModel>(
                new QueryOptions
                {
                    TableName = "expediente_archivo",
                    DefaultAlias = string.Empty,
                    Columns =
                    [
                        "ID_EXPEDIENTE AS IdExpediente",
                        "UNIDAD_CONSERVACION_ID_UNIDAD_CONSERVACION AS IdUnidadConservacion",
                        "ESTADO_EXPEDIENTE AS EstadoExpediente",
                        "estado_expediente_electronico AS EstadoExpedienteElectronico",
                        "NUMERO_FOLIOS_CONTENIDOS AS NumeroFoliosContenidos",
                        "ORDEN_INDICE AS OrdenIndice",
                        "ULTIMA_PAGINA_INDICE AS UltimaPaginaIndice",
                        "CODIGO_UNICO AS CodigoUnico"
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
                    "expediente lock OK idExpediente={IdExpediente} ordenIndice={OrdenIndice} ultimaPaginaIndice={UltimaPaginaIndice}",
                    expediente.IdExpediente,
                    expediente.OrdenIndice,
                    expediente.UltimaPaginaIndice);
            }

            return expediente;
        }

        public async Task<int> UpdateIndiceAsync(
            ExpedienteInfoModel expediente,
            IndiceElectronicoCalculationResult calculation,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (expediente == null)
            {
                throw new StorageTransactionException("ExpedienteInfoModel requerido");
            }

            if (calculation == null)
            {
                throw new StorageTransactionException("IndiceElectronicoCalculationResult requerido");
            }

            ValidateConnection(connection, transaction);

            var nuevoTotalFolios = checked(expediente.NumeroFoliosContenidos + calculation.NumeroFolios);

            var result = await _dapperCrudEngine.UpdateBeginTransAsync(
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
                        ["ORDEN_INDICE"] = calculation.NuevoOrden,
                        ["ULTIMA_PAGINA_INDICE"] = calculation.PaginaFinal,
                        ["NUMERO_FOLIOS_CONTENIDOS"] = nuevoTotalFolios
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
                throw new StorageTransactionException("Connection no está abierta");
            }
        }
    }
}
