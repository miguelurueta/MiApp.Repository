using System.Data;
using Microsoft.Extensions.Logging;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Exceptions;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Workflow
{
    public sealed class WorkflowStorageLogRepository : IWorkflowStorageLogRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<WorkflowStorageLogRepository> _logger;

        public WorkflowStorageLogRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<WorkflowStorageLogRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
        }

        public async Task<int> InsertAsync(
            WorkflowStorageLogModel model,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (model == null)
            {
                throw new StorageTransactionException("WorkflowStorageLogModel requerido");
            }

            ValidateConnection(connection, transaction);
            ValidateModel(model);

            var campos = new List<CampoParameterRegla>();
            var reglas = new Dictionary<string, object>();

            AddColumn(campos, reglas, "id_tran", model.IdAlmacen);
            AddColumn(campos, reglas, "desc_op", model.DescripcionOperacion);
            AddColumn(campos, reglas, "USER_OPER", model.UsuarioOperacion);
            AddColumn(campos, reglas, "DATE_TRANS", model.FechaTransaccion);
            AddColumn(campos, reglas, "RUT_DOCU", model.RutaDocumento);
            AddColumn(campos, reglas, "MODULO_REGISTRO", model.ModuloRegistro);
            AddColumn(campos, reglas, "GABINETE", model.NombreGabinete);
            AddColumn(campos, reglas, "CAMPOS", model.Campos);
            AddColumn(campos, reglas, "IP_TRANS", model.IpTransaccion);
            AddColumn(campos, reglas, "HORA_REGISTRO", model.HoraRegistro.ToString(@"hh\:mm\:ss"));
            AddColumn(campos, reglas, "RADICADO", model.Radicado);
            AddColumn(campos, reglas, "ID_TAREA_WF", model.IdTareaWorkflow);
            AddColumn(campos, reglas, "ID_RUTA_WF", model.IdRutaWorkflow);
            AddColumn(campos, reglas, "USER_PROPIETARIO", model.UsuarioPropietario);
            AddColumn(campos, reglas, "TIPOLOGIA_DOCUMENTAL", model.TipologiaDocumental);

            var result = await _dapperCrudEngine.InsertBeginTrandAsync(
                new QueryOptions
                {
                    TableName = "logdocuarchi",
                    DefaultAlias = string.Empty,
                    CampoParameterRegla = campos,
                    ReglasValidacionCampo = reglas
                },
                entity: new object(),
                Usuario: "StorageTransactionCoordinator",
                conn: connection,
                trans: transaction,
                returnKey: false);

            if (!result.Success)
            {
                throw new StorageTransactionException(result.ErrorMessage);
            }

            var rows = result.TotalRecords ?? 0;
            if (rows != 1)
            {
                throw new StorageTransactionException("No se insertó log workflow en logdocuarchi");
            }

            _logger.LogInformation(
                "workflow log insertado idAlmacen={IdAlmacen} idTareaWorkflow={IdTareaWorkflow} idRutaWorkflow={IdRutaWorkflow}",
                model.IdAlmacen,
                model.IdTareaWorkflow,
                model.IdRutaWorkflow);

            return rows;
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
            if (model.IdAlmacen <= 0)
            {
                throw new StorageTransactionException("IdAlmacen inválido");
            }

            if (string.IsNullOrWhiteSpace(model.UsuarioOperacion))
            {
                throw new StorageTransactionException("UsuarioOperacion requerido");
            }

            if (string.IsNullOrWhiteSpace(model.NombreGabinete))
            {
                throw new StorageTransactionException("NombreGabinete requerido");
            }

            if (model.IdTareaWorkflow <= 0)
            {
                throw new StorageTransactionException("IdTareaWorkflow inválido");
            }

            if (model.IdRutaWorkflow < 0)
            {
                throw new StorageTransactionException("IdRutaWorkflow inválido");
            }

            if (model.FechaTransaccion == default)
            {
                throw new StorageTransactionException("FechaTransaccion inválida");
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

            reglas[nombre] = valor ?? DBNull.Value;
        }
    }
}
