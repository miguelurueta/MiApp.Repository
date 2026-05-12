using System.Data;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Exceptions;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Gabinete
{
    public interface IGabineteStorageRepository
    {
        Task<int> InsertAsync(
            GabineteInsertModel model,
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class GabineteStorageRepository : IGabineteStorageRepository
    {
        private static readonly Regex SqlIdentifierRegex = new("^[a-zA-Z0-9_]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<GabineteStorageRepository> _logger;

        public GabineteStorageRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<GabineteStorageRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
        }

        public async Task<int> InsertAsync(
            GabineteInsertModel model,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (model == null)
            {
                throw new StorageTransactionException("GabineteInsertModel requerido");
            }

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

            if (string.IsNullOrWhiteSpace(model.NombreGabinete))
            {
                throw new StorageTransactionException("NombreGabinete requerido");
            }

            if (!SqlIdentifierRegex.IsMatch(model.NombreGabinete))
            {
                throw new StorageTransactionException("NombreGabinete inválido");
            }

            if (model.IdAlmacen <= 0)
            {
                throw new StorageTransactionException("IdAlmacen inválido");
            }

            if (model.Disco <= 0)
            {
                throw new StorageTransactionException("Disco inválido");
            }

            if (model.Paginas <= 0)
            {
                throw new StorageTransactionException("Paginas inválidas");
            }

            if (model.TipoDocumento <= 0)
            {
                throw new StorageTransactionException("TipoDocumento inválido");
            }

            if (model.Carpeta <= 0)
            {
                throw new StorageTransactionException("Carpeta inválida");
            }

            if (string.IsNullOrWhiteSpace(model.Usuario))
            {
                throw new StorageTransactionException("Usuario requerido");
            }

            if (model.Fecha == default)
            {
                throw new StorageTransactionException("Fecha inválida");
            }

            if (string.IsNullOrWhiteSpace(model.Hora))
            {
                throw new StorageTransactionException("Hora inválida");
            }

            if (model.CamposDinamicos == null)
            {
                throw new StorageTransactionException("CamposDinamicos requerido");
            }

            var columnasUnicas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var reglas = new Dictionary<string, object>();
            var campos = new List<CampoParameterRegla>();

            AddColumn(columnasUnicas, campos, reglas, "ID", model.IdAlmacen);
            AddColumn(columnasUnicas, campos, reglas, "DISC", model.Disco);
            AddColumn(columnasUnicas, campos, reglas, "PAG", model.Paginas);
            AddColumn(columnasUnicas, campos, reglas, "DBT", model.TipoDocumento);
            AddColumn(columnasUnicas, campos, reglas, "IDEX", model.Carpeta);
            AddColumn(columnasUnicas, campos, reglas, "USER", model.Usuario.Trim());
            AddColumn(columnasUnicas, campos, reglas, "DATE1", model.Fecha);
            AddColumn(columnasUnicas, campos, reglas, "TIME1", model.Hora.Trim());

            foreach (var campo in model.CamposDinamicos)
            {
                if (string.IsNullOrWhiteSpace(campo.Key))
                {
                    throw new StorageTransactionException("Columna dinámica vacía");
                }

                if (!SqlIdentifierRegex.IsMatch(campo.Key))
                {
                    throw new StorageTransactionException($"Columna dinámica inválida: {campo.Key}");
                }

                AddColumn(columnasUnicas, campos, reglas, campo.Key, campo.Value);
            }

            if (model.CamposDinamicos.Count == 0)
            {
                _logger.LogWarning(
                    "Insert gabinete sin campos dinamicos gabinete={NombreGabinete} idAlmacen={IdAlmacen}",
                    model.NombreGabinete,
                    model.IdAlmacen);
            }

            _logger.LogInformation(
                "Insert gabinete iniciado gabinete={NombreGabinete} idAlmacen={IdAlmacen} columnas={CantidadColumnas}",
                model.NombreGabinete,
                model.IdAlmacen,
                campos.Count);

            var result = await _dapperCrudEngine.InsertBeginTrandAsync(
                new QueryOptions
                {
                    TableName = model.NombreGabinete,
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
                throw new StorageTransactionException("Inserción en gabinete no afectó exactamente una fila");
            }

            _logger.LogInformation(
                "Insert gabinete OK gabinete={NombreGabinete} idAlmacen={IdAlmacen}",
                model.NombreGabinete,
                model.IdAlmacen);

            return rows;
        }

        private static void AddColumn(
            HashSet<string> columnasUnicas,
            List<CampoParameterRegla> campos,
            Dictionary<string, object> reglas,
            string nombre,
            object? valor)
        {
            if (!columnasUnicas.Add(nombre))
            {
                throw new StorageTransactionException($"Columna duplicada: {nombre}");
            }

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
