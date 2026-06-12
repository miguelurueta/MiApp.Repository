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

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.UnidadConservacion
{
    public interface IUnidadConservacionRepository
    {
        Task<UnidadConservacionInfoModel?> LockAsync(
            int idUnidadConservacion,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> UpdateFoliosAsync(
            UnidadConservacionInfoModel unidad,
            IndiceElectronicoCalculationResult calculation,
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class UnidadConservacionRepository : IUnidadConservacionRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<UnidadConservacionRepository> _logger;

        public UnidadConservacionRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<UnidadConservacionRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
        }

        public async Task<UnidadConservacionInfoModel?> LockAsync(
            int idUnidadConservacion,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (idUnidadConservacion <= 0)
            {
                throw new StorageTransactionException("IdUnidadConservacion inválido");
            }

            ValidateConnection(connection, transaction);

            var result = await _dapperCrudEngine.GetAllBeginTransAsync<UnidadConservacionInfoModel>(
                new QueryOptions
                {
                    TableName = "unidad_conservacion",
                    DefaultAlias = string.Empty,
                    Columns =
                    [
                        "ID_UNIDAD_CONSERVACION AS IdUnidadConservacion",
                        "CODIGO_UNICO AS CodigoUnico",
                        "ESTADO_UNIDAD_CONSERVACION AS EstadoUnidadConservacion",
                        "NUMERO_FOLIO_UNIDAD_CONSERVACION AS NumeroFolioUnidadConservacion"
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
                    "unidad lock OK idUnidad={IdUnidad} folios={Folios}",
                    unidad.IdUnidadConservacion,
                    unidad.NumeroFolioUnidadConservacion);
            }

            return unidad;
        }

        public async Task<int> UpdateFoliosAsync(
            UnidadConservacionInfoModel unidad,
            IndiceElectronicoCalculationResult calculation,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (unidad == null)
            {
                throw new StorageTransactionException("UnidadConservacionInfoModel requerido");
            }

            if (calculation == null)
            {
                throw new StorageTransactionException("IndiceElectronicoCalculationResult requerido");
            }

            ValidateConnection(connection, transaction);

            var nuevosFolios = checked(unidad.NumeroFolioUnidadConservacion + calculation.NumeroFolios);

            var result = await _dapperCrudEngine.UpdateBeginTransAsync(
                new QueryOptions
                {
                    TableName = "unidad_conservacion",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_UNIDAD_CONSERVACION"] = unidad.IdUnidadConservacion,
                        ["NUMERO_FOLIO_UNIDAD_CONSERVACION"] = unidad.NumeroFolioUnidadConservacion
                    },
                    UpdateValues = new Dictionary<string, object?>
                    {
                        ["NUMERO_FOLIO_UNIDAD_CONSERVACION"] = nuevosFolios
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
