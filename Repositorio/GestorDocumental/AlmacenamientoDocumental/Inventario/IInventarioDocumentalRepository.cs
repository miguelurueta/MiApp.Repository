using System.Data;
using Microsoft.Extensions.Logging;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Inventario;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Exceptions;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Inventario
{
    public interface IInventarioDocumentalRepository
    {
        Task<long> InsertAsync(
            InventarioDocumentalInsertModel model,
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
            InventarioDocumentalInsertModel model,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (model == null)
            {
                throw new StorageTransactionException("InventarioDocumentalInsertModel requerido");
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

            if (model.IdEmpresaDocumento <= 0)
            {
                throw new StorageTransactionException("IdEmpresaDocumento inválido");
            }

            if (model.IdDocumentoDocuarchiAlmacen <= 0)
            {
                throw new StorageTransactionException("IdDocumentoDocuarchiAlmacen inválido");
            }

            if (model.NumeroFolios <= 0)
            {
                throw new StorageTransactionException("NumeroFolios inválido");
            }

            if (string.IsNullOrWhiteSpace(model.NombreGabinete))
            {
                throw new StorageTransactionException("NombreGabinete requerido");
            }

            if (string.IsNullOrWhiteSpace(model.Tamano))
            {
                throw new StorageTransactionException("Tamano requerido");
            }

            if (string.IsNullOrWhiteSpace(model.Formato))
            {
                throw new StorageTransactionException("Formato requerido");
            }

            var normalizedModel = model;
            if (!string.IsNullOrEmpty(model.FullTextDocumento) && model.FullTextDocumento.Length > 1_000_000)
            {
                _logger.LogWarning(
                    "FullText truncado idAlmacen={IdAlmacen} longitudOriginal={LongitudOriginal}",
                    model.IdDocumentoDocuarchiAlmacen,
                    model.FullTextDocumento.Length);

                normalizedModel = new InventarioDocumentalInsertModel
                {
                    RemitDestInternoId = model.RemitDestInternoId,
                    IdUsuarioGestion = model.IdUsuarioGestion,
                    FechaDocumento = model.FechaDocumento,
                    IdAreaDepartamento = model.IdAreaDepartamento,
                    IdSerieDocumento = model.IdSerieDocumento,
                    SerieDocumento = model.SerieDocumento,
                    IdSubserieDocumento = model.IdSubserieDocumento,
                    SubserieDocumento = model.SubserieDocumento,
                    IdTipoDocumento = model.IdTipoDocumento,
                    DescripcionTipoDocumento = model.DescripcionTipoDocumento,
                    FullTextDocumento = model.FullTextDocumento[..1_000_000],
                    IdDocumentoDocuarchiAlmacen = model.IdDocumentoDocuarchiAlmacen,
                    EstadoDocumentoArchivo = model.EstadoDocumentoArchivo,
                    NombreGabinete = model.NombreGabinete,
                    NumeroFolios = model.NumeroFolios,
                    IdExpediente = model.IdExpediente,
                    Expediente = model.Expediente,
                    IdTipoExpediente = model.IdTipoExpediente,
                    IdTipoUnidadConservacion = model.IdTipoUnidadConservacion,
                    IdUnidadConservacion = model.IdUnidadConservacion,
                    IdClaseDocumento = model.IdClaseDocumento,
                    ClaseDocumento = model.ClaseDocumento,
                    FechaElaboracion = model.FechaElaboracion,
                    UnidadConserva = model.UnidadConserva,
                    NombreAreaDepartamento = model.NombreAreaDepartamento,
                    IdTipoUnidadDocumental = model.IdTipoUnidadDocumental,
                    IdEmpresaDocumento = model.IdEmpresaDocumento,
                    RadicadoDocumento = model.RadicadoDocumento,
                    SegundoNombreDocumento = model.SegundoNombreDocumento,
                    DocumentoProduccionDocumental = model.DocumentoProduccionDocumental,
                    Formato = model.Formato,
                    Tamano = model.Tamano
                };
            }

            var campos = new List<CampoParameterRegla>
            {
                BuildField("remit_dest_interno_idremit_dest_interno"),
                BuildField("ID_USUARIO_GESTION"),
                BuildField("FECHA_DOCUMENTO"),
                BuildField("ID_AREA_DEPARTAMENTO"),
                BuildField("ID_SERIE_DOCUMENTO"),
                BuildField("SERIE_DOCUMENTO"),
                BuildField("ID_SUBSERIE_DOCUMENTO"),
                BuildField("SUBSERIE_DOCUMENTO"),
                BuildField("ID_TIPO_DOCUMENTO"),
                BuildField("DESCRIPCION_TIPO_DOCUMENTO"),
                BuildField("ID_EMPRESA_DOCUMENTO"),
                BuildField("RADICADO_DOCUMENTO"),
                BuildField("FULTEXT_DOCUMENTO"),
                BuildField("ID_DOCUMENTO_DOCUARCHI_ALMACEN"),
                BuildField("ESTADO_DOCUMENTO_ARCHIVO"),
                BuildField("NOMBRE_GABINETE"),
                BuildField("NUMERO_FOLIOS"),
                BuildField("EXPEDIENTE_ARCHIVO_ID_EXPEDIENTE"),
                BuildField("EXPEDIENTE"),
                BuildField("ID_TIPO_EXPEDIENTE"),
                BuildField("ID_TIPO_UNIDAD_CONSERVACION"),
                BuildField("ID_UNIDAD_CONSERVACION"),
                BuildField("ID_CLASE_DOCUMENTO"),
                BuildField("CLASEDOCUMENTO"),
                BuildField("FECHA_ELABORACION"),
                BuildField("UNIDADCONSERVA"),
                BuildField("NOMBRE_AREA_DEPARTAMENTO"),
                BuildField("ID_TIPO_UNIDAD_DOCUMENTAL"),
                BuildField("SEGUNDO_NOMBRE_DOCUMENTO"),
                BuildField("DOCUMENTO_PRODUCION_DOCUMENTAL"),
                BuildField("FORMATO"),
                BuildField("TAMANO")
            };

            var reglas = new Dictionary<string, object>
            {
                ["remit_dest_interno_idremit_dest_interno"] = normalizedModel.RemitDestInternoId ?? (object)DBNull.Value,
                ["ID_USUARIO_GESTION"] = normalizedModel.IdUsuarioGestion,
                ["FECHA_DOCUMENTO"] = normalizedModel.FechaDocumento,
                ["ID_AREA_DEPARTAMENTO"] = normalizedModel.IdAreaDepartamento ?? (object)DBNull.Value,
                ["ID_SERIE_DOCUMENTO"] = normalizedModel.IdSerieDocumento ?? (object)DBNull.Value,
                ["SERIE_DOCUMENTO"] = string.IsNullOrWhiteSpace(normalizedModel.SerieDocumento) ? DBNull.Value : normalizedModel.SerieDocumento,
                ["ID_SUBSERIE_DOCUMENTO"] = normalizedModel.IdSubserieDocumento ?? (object)DBNull.Value,
                ["SUBSERIE_DOCUMENTO"] = string.IsNullOrWhiteSpace(normalizedModel.SubserieDocumento) ? DBNull.Value : normalizedModel.SubserieDocumento,
                ["ID_TIPO_DOCUMENTO"] = normalizedModel.IdTipoDocumento ?? (object)DBNull.Value,
                ["DESCRIPCION_TIPO_DOCUMENTO"] = string.IsNullOrWhiteSpace(normalizedModel.DescripcionTipoDocumento) ? DBNull.Value : normalizedModel.DescripcionTipoDocumento,
                ["ID_EMPRESA_DOCUMENTO"] = normalizedModel.IdEmpresaDocumento,
                ["RADICADO_DOCUMENTO"] = string.IsNullOrWhiteSpace(normalizedModel.RadicadoDocumento) ? DBNull.Value : normalizedModel.RadicadoDocumento,
                ["FULTEXT_DOCUMENTO"] = normalizedModel.FullTextDocumento ?? string.Empty,
                ["ID_DOCUMENTO_DOCUARCHI_ALMACEN"] = normalizedModel.IdDocumentoDocuarchiAlmacen,
                ["ESTADO_DOCUMENTO_ARCHIVO"] = normalizedModel.EstadoDocumentoArchivo,
                ["NOMBRE_GABINETE"] = normalizedModel.NombreGabinete,
                ["NUMERO_FOLIOS"] = normalizedModel.NumeroFolios,
                ["EXPEDIENTE_ARCHIVO_ID_EXPEDIENTE"] = normalizedModel.IdExpediente ?? (object)DBNull.Value,
                ["EXPEDIENTE"] = string.IsNullOrWhiteSpace(normalizedModel.Expediente) ? DBNull.Value : normalizedModel.Expediente,
                ["ID_TIPO_EXPEDIENTE"] = normalizedModel.IdTipoExpediente ?? (object)DBNull.Value,
                ["ID_TIPO_UNIDAD_CONSERVACION"] = normalizedModel.IdTipoUnidadConservacion ?? (object)DBNull.Value,
                ["ID_UNIDAD_CONSERVACION"] = normalizedModel.IdUnidadConservacion ?? (object)DBNull.Value,
                ["ID_CLASE_DOCUMENTO"] = normalizedModel.IdClaseDocumento ?? (object)DBNull.Value,
                ["CLASEDOCUMENTO"] = string.IsNullOrWhiteSpace(normalizedModel.ClaseDocumento) ? DBNull.Value : normalizedModel.ClaseDocumento,
                ["FECHA_ELABORACION"] = normalizedModel.FechaElaboracion ?? (object)DBNull.Value,
                ["UNIDADCONSERVA"] = string.IsNullOrWhiteSpace(normalizedModel.UnidadConserva) ? DBNull.Value : normalizedModel.UnidadConserva,
                ["NOMBRE_AREA_DEPARTAMENTO"] = string.IsNullOrWhiteSpace(normalizedModel.NombreAreaDepartamento) ? DBNull.Value : normalizedModel.NombreAreaDepartamento,
                ["ID_TIPO_UNIDAD_DOCUMENTAL"] = normalizedModel.IdTipoUnidadDocumental ?? (object)DBNull.Value,
                ["SEGUNDO_NOMBRE_DOCUMENTO"] = string.IsNullOrWhiteSpace(normalizedModel.SegundoNombreDocumento) ? DBNull.Value : normalizedModel.SegundoNombreDocumento,
                ["DOCUMENTO_PRODUCION_DOCUMENTAL"] = normalizedModel.DocumentoProduccionDocumental,
                ["FORMATO"] = normalizedModel.Formato ?? string.Empty,
                ["TAMANO"] = normalizedModel.Tamano ?? string.Empty
            };

            _logger.LogInformation(
                "Insert inventario iniciado idAlmacen={IdAlmacen} nombreGabinete={NombreGabinete}",
                normalizedModel.IdDocumentoDocuarchiAlmacen,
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
                normalizedModel.IdDocumentoDocuarchiAlmacen);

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
