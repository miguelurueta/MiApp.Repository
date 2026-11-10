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
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.Core
{
    public interface IRespuestaRadicadoAnexoWriteRepository
    {
        Task<StorageAnexoRespuestaParentValidationRow?> ValidateRespuestaRadicadoAsync(
            long idRespuestaRadicado,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<StorageAnexoRespuestaExistingRow?> ExistsAnexoRespuestaAsync(
            long idRespuestaRadicado,
            long idAlmacen,
            string nombreGabinete,
            IDbConnection connection,
            IDbTransaction transaction);

        Task<int> InsertAnexoRespuestaAsync(
            long idRespuestaRadicado,
            long idAlmacen,
            string nombreGabinete,
            string nombreArchivo,
            IDbConnection connection,
            IDbTransaction transaction,
            string usuario);

        Task<IReadOnlyList<StorageAnexoRespuestaSchemaColumnRow>> ValidateSourceOfTruthAsync(
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class RespuestaRadicadoAnexoWriteRepository : IRespuestaRadicadoAnexoWriteRepository
    {
        private readonly IDapperCrudEngine _engine;

        public RespuestaRadicadoAnexoWriteRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        /// <summary>Consulta y bloquea la respuesta que recibirá el anexo.</summary>
        /// <param name="idRespuestaRadicado">Identificador positivo de la respuesta.</param>
        /// <param name="connection">Conexión abierta del almacenamiento.</param>
        /// <param name="transaction">Transacción activa del llamador.</param>
        /// <returns>Fila encontrada o null si no existe.</returns>
        public async Task<StorageAnexoRespuestaParentValidationRow?> ValidateRespuestaRadicadoAsync(
            long idRespuestaRadicado,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            ValidateTransaction(connection, transaction);
            if (idRespuestaRadicado <= 0)
            {
                throw new ArgumentException("IdRespuestaRadicado invalido", nameof(idRespuestaRadicado));
            }

            var result = await _engine.GetAllBeginTransAsync<StorageAnexoRespuestaParentValidationRow>(
                new QueryOptions
                {
                    TableName = "ra_respuesta_radicado",
                    Columns =
                    [
                        "ID_RESPUESTA_RADICADO AS IdRespuestaRadicado",
                        "RADICADO AS Radicado",
                        "ESTADO_RESPUESTA AS EstadoRespuesta",
                        "ESTADO_APROBACION AS EstadoAprobacion",
                        "ID_IMAGEN_RESPUESTA AS IdImagenRespuesta",
                        "GABINETE_RESPUESTA AS GabineteRespuesta"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_RESPUESTA_RADICADO"] = idRespuestaRadicado
                    },
                    Limit = 1,
                    LockMode = QueryLockMode.ForUpdate
                },
                connection,
                transaction,
                OptionForUpdate: true);

            if (result == null || !result.Success)
            {
                throw CrearFalloDePersistencia("ValidateParent", result?.Cause);
            }

            return result.Data?.FirstOrDefault();
        }

        /// <summary>Busca una relación de anexo que ya esté registrada.</summary>
        /// <param name="idRespuestaRadicado">Identificador de la respuesta.</param>
        /// <param name="idAlmacen">Identificador de almacenamiento.</param>
        /// <param name="nombreGabinete">Gabinete asociado al documento.</param>
        /// <param name="connection">Conexión abierta del almacenamiento.</param>
        /// <param name="transaction">Transacción activa del llamador.</param>
        /// <returns>Relación encontrada o null.</returns>
        public async Task<StorageAnexoRespuestaExistingRow?> ExistsAnexoRespuestaAsync(
            long idRespuestaRadicado,
            long idAlmacen,
            string nombreGabinete,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            ValidateTransaction(connection, transaction);
            if (idRespuestaRadicado <= 0)
            {
                throw new ArgumentException("IdRespuestaRadicado invalido", nameof(idRespuestaRadicado));
            }

            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            var result = await _engine.GetAllBeginTransAsync<StorageAnexoRespuestaExistingRow>(
                new QueryOptions
                {
                    TableName = "ra_anexos_respuesta",
                    Columns =
                    [
                        "id_anexo_respuesta AS IdAnexoRespuesta",
                        "ra_respuesta_radicado_ID_RESPUESTA_RADICADO AS IdRespuestaRadicado",
                        "id_imagen_gabinete AS IdAlmacen",
                        "nombre_gabinete AS NombreGabinete",
                        "nombre_archivo AS NombreArchivo"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ra_respuesta_radicado_ID_RESPUESTA_RADICADO"] = idRespuestaRadicado,
                        ["id_imagen_gabinete"] = idAlmacen,
                        ["nombre_gabinete"] = nombreGabinete.Trim()
                    },
                    Limit = 1,
                    LockMode = QueryLockMode.ForUpdate
                },
                connection,
                transaction,
                OptionForUpdate: true);

            if (result == null || !result.Success)
            {
                throw CrearFalloDePersistencia("CheckDuplicate", result?.Cause);
            }

            return result.Data?.FirstOrDefault();
        }

        /// <summary>Registra la relación de anexo con la conexión y transacción del almacenamiento.</summary>
        /// <param name="idRespuestaRadicado">Identificador de la respuesta.</param>
        /// <param name="idAlmacen">Identificador de almacenamiento.</param>
        /// <param name="nombreGabinete">Gabinete asociado al documento.</param>
        /// <param name="nombreArchivo">Nombre del archivo en la relación.</param>
        /// <param name="connection">Conexión abierta del almacenamiento.</param>
        /// <param name="transaction">Transacción activa del llamador.</param>
        /// <param name="usuario">Identidad del llamador para la operación de escritura.</param>
        /// <returns>Identificador positivo de la relación insertada.</returns>
        public async Task<int> InsertAnexoRespuestaAsync(
            long idRespuestaRadicado,
            long idAlmacen,
            string nombreGabinete,
            string nombreArchivo,
            IDbConnection connection,
            IDbTransaction transaction,
            string usuario)
        {
            ValidateTransaction(connection, transaction);
            var (campos, reglas) = BuildColumns(idRespuestaRadicado, idAlmacen, nombreGabinete, nombreArchivo);

            var result = await _engine.InsertBeginTrandAsync(
                new QueryOptions
                {
                    TableName = "ra_anexos_respuesta",
                    CampoParameterRegla = campos,
                    ReglasValidacionCampo = reglas
                },
                entity: new object(),
                Usuario: string.IsNullOrWhiteSpace(usuario) ? nameof(RespuestaRadicadoAnexoWriteRepository) : usuario.Trim(),
                conn: connection,
                trans: transaction,
                returnKey: true,
                keyName: "id_anexo_respuesta");

            if (result == null || !result.Success)
            {
                throw CrearFalloDePersistencia("InsertAttachment", result?.Cause);
            }

            var id = result.Data?.FirstOrDefault() ?? 0;
            if (id <= 0)
            {
                throw new InvalidOperationException("No se obtuvo id_anexo_respuesta insertado");
            }

            return id;
        }

        /// <summary>Consulta el esquema de la tabla de anexos para que el servicio valide sus columnas.</summary>
        /// <param name="connection">Conexión abierta del almacenamiento.</param>
        /// <param name="transaction">Transacción activa del llamador.</param>
        /// <returns>Columnas encontradas para la tabla de anexos.</returns>
        public async Task<IReadOnlyList<StorageAnexoRespuestaSchemaColumnRow>> ValidateSourceOfTruthAsync(
            IDbConnection connection,
            IDbTransaction transaction)
        {
            ValidateTransaction(connection, transaction);

            var result = await _engine.GetAllBeginTransAsync<StorageAnexoRespuestaSchemaColumnRow>(
                new QueryOptions
                {
                    TableName = "information_schema.COLUMNS",
                    Columns =
                    [
                        "COLUMN_NAME AS ColumnName",
                        "DATA_TYPE AS DataType",
                        "IS_NULLABLE AS IsNullable",
                        "CHARACTER_MAXIMUM_LENGTH AS CharacterMaximumLength",
                        "COLUMN_KEY AS ColumnKey"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["TABLE_NAME"] = "ra_anexos_respuesta"
                    }
                },
                connection,
                transaction,
                OptionForUpdate: false);

            if (result == null || !result.Success)
            {
                throw CrearFalloDePersistencia("ReadAttachmentSchema", result?.Cause);
            }

            return result.Data?.ToList() ?? [];
        }

        /// <summary>Conserva la causa de persistencia en el diagnóstico interno del anexo.</summary>
        /// <param name="operacion">Nombre de la operación de persistencia que falló.</param>
        /// <param name="causa">Excepción disponible del proveedor. Puede ser null.</param>
        /// <returns>Excepción diagnóstica con mensaje controlado y causa interna.</returns>
        private static DatabaseOperationDiagnosticException CrearFalloDePersistencia(string operacion, Exception? causa)
        {
            var diagnostico = new DatabaseOperationDiagnostics();
            diagnostico.Capture(operacion, causa);
            return new DatabaseOperationDiagnosticException(diagnostico);
        }

        private static (List<CampoParameterRegla> Campos, Dictionary<string, object> Reglas) BuildColumns(
            long idRespuestaRadicado,
            long idAlmacen,
            string nombreGabinete,
            string nombreArchivo)
        {
            var campos = new List<CampoParameterRegla>();
            var reglas = new Dictionary<string, object>();

            AddColumn(campos, reglas, "ra_respuesta_radicado_ID_RESPUESTA_RADICADO", idRespuestaRadicado);
            AddColumn(campos, reglas, "id_imagen_gabinete", idAlmacen);
            AddColumn(campos, reglas, "nombre_gabinete", nombreGabinete.Trim());
            AddColumn(campos, reglas, "nombre_archivo", nombreArchivo.Trim());

            return (campos, reglas);
        }

        private static void AddColumn(
            List<CampoParameterRegla> campos,
            Dictionary<string, object> reglas,
            string nombre,
            object valor)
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

            reglas[nombre] = valor;
        }

        private static void ValidateTransaction(IDbConnection connection, IDbTransaction transaction)
        {
            if (connection == null)
            {
                throw new ArgumentNullException(nameof(connection));
            }

            if (transaction == null)
            {
                throw new ArgumentNullException(nameof(transaction));
            }

            if (connection.State != ConnectionState.Open)
            {
                throw new InvalidOperationException("Connection no esta abierta");
            }
        }
    }
}
