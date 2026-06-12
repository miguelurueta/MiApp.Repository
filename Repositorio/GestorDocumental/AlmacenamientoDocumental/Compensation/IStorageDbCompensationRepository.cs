using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Physical;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Metadata;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Inventario;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Expediente;
using System.Data;
using System.Text.RegularExpressions;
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

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Compensation
{
    public interface IStorageDbCompensationRepository
    {
        Task<bool> RevertDiskUsageAsync(
            StorageCompensationDbPlan plan,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<bool> DeleteGabineteRecordAsync(
            string nombreGabinete,
            long idAlmacen,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<bool> AnnulInventarioAsync(
            long? idRegistroProduccionDocumental,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<bool> DeleteIndiceElectronicoAsync(
            long? idRegistroProduccionDocumental,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<bool> DeleteWorkflowLogAsync(
            long idAlmacen,
            bool workflowLogInserted,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<bool> WriteAuditAsync(
            StorageCompensationDbPlan plan,
            StorageCompensationDbResult result,
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class StorageDbCompensationRepository : IStorageDbCompensationRepository
    {
        private static readonly Regex SqlIdentifierRegex = new("^[a-zA-Z0-9_]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public StorageDbCompensationRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<bool> RevertDiskUsageAsync(
            StorageCompensationDbPlan plan,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            ValidateConnection(connection, transaction);

            var lockResult = await _dapperCrudEngine.GetAllBeginTransAsync<DiskQuotaStatusModel>(
                new QueryOptions
                {
                    TableName = "disco_detalle",
                    DefaultAlias = string.Empty,
                    Columns =
                    [
                        "disco AS Disco",
                        "gabinete AS NombreGabinete",
                        "NUMERO_IMAGENES AS NumeroImagenes",
                        "NUMPAG_CARP AS NumPagCarp"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["disco"] = plan.Disco,
                        ["gabinete"] = plan.NombreGabinete
                    },
                    Limit = 1,
                    LockMode = QueryLockMode.ForUpdate
                },
                connection,
                transaction,
                false);

            if (!lockResult.Success)
            {
                throw new StorageTransactionException(lockResult.ErrorMessage);
            }

            var status = lockResult.Data.FirstOrDefault();
            if (status == null)
            {
                return false;
            }

            if (status.NumPagCarp != plan.NewFolderPages)
            {
                return true;
            }

            var nuevoNumeroImagenes = Math.Max(0, status.NumeroImagenes - plan.NumeroPaginasDocumento);
            var updateResult = await _dapperCrudEngine.UpdateBeginTransAsync(
                new QueryOptions
                {
                    TableName = "disco_detalle",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["disco"] = plan.Disco,
                        ["gabinete"] = plan.NombreGabinete,
                        ["NUMERO_IMAGENES"] = status.NumeroImagenes,
                        ["NUMPAG_CARP"] = plan.NewFolderPages
                    },
                    UpdateValues = new Dictionary<string, object?>
                    {
                        ["NUMERO_IMAGENES"] = nuevoNumeroImagenes,
                        ["NUMPAG_CARP"] = plan.PreviousFolderPages
                    }
                },
                connection,
                transaction,
                "StorageDbCompensationService");

            if (!updateResult.Success)
            {
                throw new StorageTransactionException(updateResult.ErrorMessage);
            }

            return (updateResult.TotalRecords ?? 0) == 1;
        }

        public async Task<bool> DeleteGabineteRecordAsync(
            string nombreGabinete,
            long idAlmacen,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            ValidateConnection(connection, transaction);

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new StorageTransactionException("NombreGabinete requerido para compensación");
            }

            if (!SqlIdentifierRegex.IsMatch(nombreGabinete))
            {
                throw new StorageTransactionException("NombreGabinete inválido para compensación");
            }

            var deleteResult = await _dapperCrudEngine.DeleteBeginTransAsync<object>(
                new QueryOptions
                {
                    TableName = nombreGabinete,
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["ID"] = idAlmacen
                    }
                },
                connection,
                transaction);

            if (!deleteResult.Success)
            {
                throw new StorageTransactionException(deleteResult.ErrorMessage);
            }

            return (deleteResult.TotalRecords ?? 0) <= 1;
        }

        public async Task<bool> AnnulInventarioAsync(
            long? idRegistroProduccionDocumental,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            ValidateConnection(connection, transaction);

            if (!idRegistroProduccionDocumental.HasValue || idRegistroProduccionDocumental.Value <= 0)
            {
                return true;
            }

            var updateResult = await _dapperCrudEngine.UpdateBeginTransAsync(
                new QueryOptions
                {
                    TableName = "registro_producion_documental",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_REGISTRO_PRODUCION_DOCUMENTAL"] = idRegistroProduccionDocumental.Value
                    },
                    UpdateValues = new Dictionary<string, object?>
                    {
                        ["ESTADO_ELIMINA_ERROR_ALMACENAMIENTO"] = 1
                    }
                },
                connection,
                transaction,
                "StorageDbCompensationService");

            if (!updateResult.Success)
            {
                throw new StorageTransactionException(updateResult.ErrorMessage);
            }

            return true;
        }

        public async Task<bool> DeleteIndiceElectronicoAsync(
            long? idRegistroProduccionDocumental,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            ValidateConnection(connection, transaction);

            if (!idRegistroProduccionDocumental.HasValue || idRegistroProduccionDocumental.Value <= 0)
            {
                return false;
            }

            var deleteResult = await _dapperCrudEngine.DeleteBeginTransAsync<object>(
                new QueryOptions
                {
                    TableName = "ra_cert_indice_expediente",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["registro_producion_documental_ID_REGISTRO_PRODUCION_DOCUMENTAL"] = idRegistroProduccionDocumental.Value
                    }
                },
                connection,
                transaction);

            if (!deleteResult.Success)
            {
                throw new StorageTransactionException(deleteResult.ErrorMessage);
            }

            return (deleteResult.TotalRecords ?? 0) > 0;
        }

        public async Task<bool> DeleteWorkflowLogAsync(
            long idAlmacen,
            bool workflowLogInserted,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            ValidateConnection(connection, transaction);

            if (!workflowLogInserted)
            {
                return true;
            }

            var deleteResult = await _dapperCrudEngine.DeleteBeginTransAsync<object>(
                new QueryOptions
                {
                    TableName = "logdocuarchi",
                    DefaultAlias = string.Empty,
                    Filters = new Dictionary<string, object>
                    {
                        ["id_tran"] = idAlmacen
                    }
                },
                connection,
                transaction);

            if (!deleteResult.Success)
            {
                throw new StorageTransactionException(deleteResult.ErrorMessage);
            }

            return true;
        }

        public async Task<bool> WriteAuditAsync(
            StorageCompensationDbPlan plan,
            StorageCompensationDbResult result,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            ValidateConnection(connection, transaction);

            var campos = new List<CampoParameterRegla>();
            var reglas = new Dictionary<string, object>();

            AddColumn(campos, reglas, "REQUEST_ID", plan.RequestId);
            AddColumn(campos, reglas, "ID_ALMACEN", plan.IdAlmacen);
            AddColumn(campos, reglas, "ID_REGISTRO_PRODUCCION_DOCUMENTAL", plan.IdRegistroProduccionDocumental);
            AddColumn(campos, reglas, "FASE_ERROR", "PHYSICAL_POST_COMMIT");
            AddColumn(campos, reglas, "ACCIONES", "DB_COMPENSATION");
            AddColumn(campos, reglas, "RESULTADO", result.Estado.ToString().ToUpperInvariant());
            AddColumn(campos, reglas, "DURACION_MS", result.DuracionMs);
            AddColumn(campos, reglas, "FECHA_LOG", DateTime.UtcNow);

            var insertResult = await _dapperCrudEngine.InsertBeginTrandAsync(
                new QueryOptions
                {
                    TableName = "ra_log_sotorage_compensacion",
                    DefaultAlias = string.Empty,
                    CampoParameterRegla = campos,
                    ReglasValidacionCampo = reglas
                },
                entity: new object(),
                Usuario: "StorageDbCompensationService",
                conn: connection,
                trans: transaction,
                returnKey: false);

            if (!insertResult.Success)
            {
                return false;
            }

            return (insertResult.TotalRecords ?? 0) == 1;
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

        private static void AddColumn(
            List<CampoParameterRegla> campos,
            Dictionary<string, object> reglas,
            string nombre,
            object? valor)
        {
            campos.Add(new CampoParameterRegla
            {
                Nombre = nombre,
                CampoTipo = new CampoTipo
                {
                    Tipo = "object",
                    EsUnico = false
                }
            });

            reglas[nombre] = valor ?? null!;
        }
    }
}
