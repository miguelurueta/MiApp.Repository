using System.Data;
using Microsoft.Extensions.Logging;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Exceptions;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Inventario
{
    public interface IInventarioDocumentalRepository
    {
        Task<long> InsertAsync(
            InventarioInsertModel model,
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class InventarioDocumentalRepository : IInventarioDocumentalRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<InventarioDocumentalRepository> _logger;

        public InventarioDocumentalRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<InventarioDocumentalRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
        }

        public async Task<long> InsertAsync(
            InventarioInsertModel model,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (model == null)
            {
                throw new StorageTransactionException("InventarioInsertModel requerido");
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

            if (model.IdUsuarioGestion <= 0)
            {
                throw new StorageTransactionException("IdUsuarioGestion inválido");
            }

            if (model.IdEmpresa <= 0)
            {
                throw new StorageTransactionException("IdEmpresa inválido");
            }

            if (model.IdAlmacen <= 0)
            {
                throw new StorageTransactionException("IdAlmacen inválido");
            }

            if (model.NumeroFolios <= 0)
            {
                throw new StorageTransactionException("NumeroFolios inválido");
            }

            if (string.IsNullOrWhiteSpace(model.NombreGabinete))
            {
                throw new StorageTransactionException("NombreGabinete requerido");
            }

            var normalizedModel = model;
            if (!string.IsNullOrEmpty(model.FullText) && model.FullText.Length > 1_000_000)
            {
                _logger.LogWarning(
                    "FullText truncado idAlmacen={IdAlmacen} longitudOriginal={LongitudOriginal}",
                    model.IdAlmacen,
                    model.FullText.Length);

                normalizedModel = new InventarioInsertModel
                {
                    IdUsuarioGestion = model.IdUsuarioGestion,
                    IdEmpresa = model.IdEmpresa,
                    Radicado = model.Radicado,
                    FullText = model.FullText[..1_000_000],
                    NumeroFolios = model.NumeroFolios,
                    IdAlmacen = model.IdAlmacen,
                    NombreGabinete = model.NombreGabinete,
                    Formato = model.Formato,
                    Tamano = model.Tamano
                };
            }

            var campos = new List<CampoParameterRegla>
            {
                BuildField("ID_USUARIO_GESTION"),
                BuildField("ID_EMPRESA_DOCUMENTO"),
                BuildField("RADICADO_DOCUMENTO"),
                BuildField("FULTEXT_DOCUMENTO"),
                BuildField("NUMERO_FOLIOS"),
                BuildField("ID_DOCUMENTO_DOCUARCHI_ALMACEN"),
                BuildField("NOMBRE_GABINETE"),
                BuildField("FORMATO"),
                BuildField("TAMANO")
            };

            var reglas = new Dictionary<string, object>
            {
                ["ID_USUARIO_GESTION"] = normalizedModel.IdUsuarioGestion,
                ["ID_EMPRESA_DOCUMENTO"] = normalizedModel.IdEmpresa,
                ["RADICADO_DOCUMENTO"] = normalizedModel.Radicado ?? string.Empty,
                ["FULTEXT_DOCUMENTO"] = normalizedModel.FullText ?? string.Empty,
                ["NUMERO_FOLIOS"] = normalizedModel.NumeroFolios,
                ["ID_DOCUMENTO_DOCUARCHI_ALMACEN"] = normalizedModel.IdAlmacen,
                ["NOMBRE_GABINETE"] = normalizedModel.NombreGabinete,
                ["FORMATO"] = normalizedModel.Formato ?? string.Empty,
                ["TAMANO"] = normalizedModel.Tamano ?? string.Empty
            };

            _logger.LogInformation(
                "Insert inventario iniciado idAlmacen={IdAlmacen} nombreGabinete={NombreGabinete}",
                normalizedModel.IdAlmacen,
                normalizedModel.NombreGabinete);

            var result = await _dapperCrudEngine.InsertBeginTrandAsync(
                new QueryOptions
                {
                    TableName = "registro_producion_documental",
                    DefaultAlias = string.Empty,
                    CampoParameterRegla = campos,
                    ReglasValidacionCampo = reglas
                },
                entity: new object(),
                Usuario: "StorageTransactionCoordinator",
                conn: connection,
                trans: transaction,
                returnKey: true,
                keyName: "ID_REGISTRO_PRODUCION_DOCUMENTAL");

            if (!result.Success)
            {
                throw new StorageTransactionException(result.ErrorMessage);
            }

            var id = result.Data.FirstOrDefault();
            if (id <= 0)
            {
                throw new StorageTransactionException("No se obtuvo Id de inventario documental");
            }

            _logger.LogInformation(
                "Insert inventario OK idInventario={IdInventario} idAlmacen={IdAlmacen}",
                id,
                normalizedModel.IdAlmacen);

            return id;
        }

        private static CampoParameterRegla BuildField(string nombre)
        {
            return new CampoParameterRegla
            {
                Nombre = nombre,
                CampoTipo = new CampoTipo
                {
                    Tipo = "object",
                    EsUnico = false
                }
            };
        }
    }
}
