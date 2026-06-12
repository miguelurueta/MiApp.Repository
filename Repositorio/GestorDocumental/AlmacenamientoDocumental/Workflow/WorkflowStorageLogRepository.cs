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
using MiApp.Models.Models.GestorDocumental.Common.Audit;
using MiApp.Repository.Repositorio.GestorDocumental.Common.Audit;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Workflow
{
    public sealed class WorkflowStorageLogRepository : IWorkflowStorageLogRepository
    {
        private readonly ILogDocuarchiRepository _logDocuarchiRepository;
        private readonly ILogger<WorkflowStorageLogRepository> _logger;

        public WorkflowStorageLogRepository(
            ILogDocuarchiRepository logDocuarchiRepository,
            ILogger<WorkflowStorageLogRepository> logger)
        {
            _logDocuarchiRepository = logDocuarchiRepository;
            _logger = logger;
        }

        public async Task<int> InsertAsync(
            WorkflowStorageLogModel model,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            try
            {
                if (model == null)
                {
                    throw new StorageTransactionException("WorkflowStorageLogModel requerido");
                }

                ValidateConnection(connection, transaction);
                ValidateModel(model);

                var rows = await _logDocuarchiRepository.InsertBeginTransAsync(
                    new LogDocuarchiEntryModel
                    {
                        IdTran = model.IdTran,
                        DescOp = model.DescOp,
                        UserOper = model.UserOper,
                        DateTrans = model.DateTrans,
                        RutDocu = model.RutDocu,
                        ModuloRegistro = model.ModuloRegistro,
                        Gabinete = model.Gabinete,
                        Campos = model.Campos,
                        IpTrans = model.IpTrans,
                        HoraRegistro = model.HoraRegistro,
                        Radicado = model.Radicado,
                        IdTareaWorkflow = model.IdTareaWorkflow,
                        IdRutaWorkflow = model.IdRutaWorkflow,
                        UserPropietario = model.UserPropietario,
                        TipologiaDocumental = model.TipologiaDocumental
                    },
                    connection,
                    transaction,
                    "StorageTransactionCoordinator");

                _logger.LogInformation(
                    "workflow log insertado idTran={IdTran} idTareaWorkflow={IdTareaWorkflow} idRutaWorkflow={IdRutaWorkflow} gabinete={Gabinete}",
                    model.IdTran,
                    model.IdTareaWorkflow,
                    model.IdRutaWorkflow,
                    model.Gabinete);

                return rows;
            }
            catch (StorageTransactionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new StorageTransactionException($"InsertAsync workflow log error: {ex.Message}");
            }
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

        private static void ValidateModel(WorkflowStorageLogModel model)
        {
            if (model.IdTran <= 0)
            {
                throw new StorageTransactionException("IdTran inválido");
            }

            if (string.IsNullOrWhiteSpace(model.DescOp))
            {
                throw new StorageTransactionException("DescOp requerido");
            }

            if (string.IsNullOrWhiteSpace(model.UserOper))
            {
                throw new StorageTransactionException("UserOper requerido");
            }

            if (model.DateTrans == default)
            {
                throw new StorageTransactionException("DateTrans inválido");
            }

            if (string.IsNullOrWhiteSpace(model.RutDocu))
            {
                throw new StorageTransactionException("RutDocu requerido");
            }

            if (string.IsNullOrWhiteSpace(model.ModuloRegistro))
            {
                throw new StorageTransactionException("ModuloRegistro requerido");
            }

            if (string.IsNullOrWhiteSpace(model.Gabinete))
            {
                throw new StorageTransactionException("Gabinete requerido");
            }

            if (model.IdTareaWorkflow <= 0)
            {
                throw new StorageTransactionException("IdTareaWorkflow inválido");
            }

            if (model.IdRutaWorkflow < 0)
            {
                throw new StorageTransactionException("IdRutaWorkflow inválido");
            }

            if (string.IsNullOrWhiteSpace(model.UserPropietario))
            {
                throw new StorageTransactionException("UserPropietario requerido");
            }
        }

    }
}
