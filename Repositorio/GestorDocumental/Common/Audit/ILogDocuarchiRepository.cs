using System.Data;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Exceptions;
using MiApp.Models.Models.GestorDocumental.Common.Audit;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Common.Audit
{
    public interface ILogDocuarchiRepository
    {
        Task<int> InsertAsync(LogDocuarchiEntryModel model, string defaultDbAlias);
        Task<int> InsertBeginTransAsync(
            LogDocuarchiEntryModel model,
            IDbConnection connection,
            IDbTransaction transaction,
            string usuario);
    }

    public sealed class LogDocuarchiRepository : ILogDocuarchiRepository
    {
        private readonly IDapperCrudEngine _engine;

        public LogDocuarchiRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<int> InsertAsync(LogDocuarchiEntryModel model, string defaultDbAlias)
        {
            try
            {
                ValidateModel(model);
                var (campos, reglas) = BuildColumns(model);

                var result = await _engine.InsertDynamicWithValidationAsync(
                    new QueryOptions
                    {
                        TableName = "logdocuarchi",
                        DefaultAlias = defaultDbAlias,
                        CampoParameterRegla = campos,
                        ReglasValidacionCampo = reglas
                    },
                    "LogDocuarchiRepository",
                    returnKey: false);

                if (!result.Success)
                {
                    throw new StorageTransactionException(result.ErrorMessage);
                }

                var rows = result.TotalRecords ?? 0;
                if (rows != 1)
                {
                    throw new StorageTransactionException("No se insertó registro en logdocuarchi");
                }

                return rows;
            }
            catch (StorageTransactionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new StorageTransactionException($"InsertAsync logdocuarchi error: {ex.Message}");
            }
        }

        public async Task<int> InsertBeginTransAsync(
            LogDocuarchiEntryModel model,
            IDbConnection connection,
            IDbTransaction transaction,
            string usuario)
        {
            try
            {
                ValidateModel(model);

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

                if (string.IsNullOrWhiteSpace(usuario))
                {
                    usuario = "LogDocuarchiRepository";
                }

                var (campos, reglas) = BuildColumns(model);
                var result = await _engine.InsertBeginTrandAsync(
                    new QueryOptions
                    {
                        TableName = "logdocuarchi",
                        DefaultAlias = string.Empty,
                        CampoParameterRegla = campos,
                        ReglasValidacionCampo = reglas
                    },
                    entity: new object(),
                    Usuario: usuario,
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
                    throw new StorageTransactionException("No se insertó registro en logdocuarchi");
                }

                return rows;
            }
            catch (StorageTransactionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new StorageTransactionException($"InsertBeginTransAsync logdocuarchi error: {ex.Message}");
            }
        }

        private static (List<CampoParameterRegla> Campos, Dictionary<string, object> Reglas) BuildColumns(LogDocuarchiEntryModel model)
        {
            var campos = new List<CampoParameterRegla>();
            var reglas = new Dictionary<string, object>();

            AddColumn(campos, reglas, "id_tran", model.IdTran);
            AddColumn(campos, reglas, "desc_op", model.DescOp);
            AddColumn(campos, reglas, "USER_OPER", model.UserOper);
            AddColumn(campos, reglas, "DATE_TRANS", model.DateTrans);
            AddColumn(campos, reglas, "RUT_DOCU", model.RutDocu);
            AddColumn(campos, reglas, "GABINETE", model.Gabinete);
            AddColumn(campos, reglas, "CAMPOS", model.Campos);
            AddColumn(campos, reglas, "IP_TRANS", model.IpTrans);
            AddColumn(campos, reglas, "HORA_REGISTRO", model.HoraRegistro);
            AddColumn(campos, reglas, "MODULO_REGISTRO", ResolveModuloRegistro(model.ModuloRegistro));
            AddColumn(campos, reglas, "RADICADO", model.Radicado);
            AddColumn(campos, reglas, "ID_TAREA_WF", model.IdTareaWorkflow);
            AddColumn(campos, reglas, "ID_RUTA_WF", model.IdRutaWorkflow);
            AddColumn(campos, reglas, "USER_PROPIETARIO", model.UserPropietario);
            AddColumn(campos, reglas, "TIPOLOGIA_DOCUMENTAL", model.TipologiaDocumental);

            return (campos, reglas);
        }

        private static void ValidateModel(LogDocuarchiEntryModel model)
        {
            if (model == null)
            {
                throw new StorageTransactionException("LogDocuarchiEntryModel requerido");
            }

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

            if (string.IsNullOrWhiteSpace(model.Gabinete))
            {
                throw new StorageTransactionException("Gabinete requerido");
            }

            if (string.IsNullOrWhiteSpace(model.RutDocu))
            {
                throw new StorageTransactionException("RutDocu requerido");
            }

            if (string.IsNullOrWhiteSpace(model.HoraRegistro))
            {
                throw new StorageTransactionException("HoraRegistro requerido");
            }
        }

        private static string ResolveModuloRegistro(string? moduloRegistro)
        {
            if (string.IsNullOrWhiteSpace(moduloRegistro))
            {
                return AuditModuleCatalog.Docuarchi;
            }

            if (AuditModuleCatalog.TryNormalize(moduloRegistro, out var normalized))
            {
                return normalized;
            }

            throw new StorageTransactionException($"ModuloRegistro invalido: {moduloRegistro.Trim()}");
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
