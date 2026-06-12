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

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.IndiceElectronico
{
    public interface IIndiceElectronicoRepository
    {
        Task<long> InsertAsync(
            IndiceElectronicoInsertModel model,
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class IndiceElectronicoRepository : IIndiceElectronicoRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<IndiceElectronicoRepository> _logger;

        public IndiceElectronicoRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<IndiceElectronicoRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
        }

        public async Task<long> InsertAsync(
            IndiceElectronicoInsertModel model,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (model == null)
            {
                throw new StorageTransactionException("IndiceElectronicoInsertModel requerido");
            }

            ValidateConnection(connection, transaction);
            ValidateModel(model);

            var campos = new List<CampoParameterRegla>();
            var reglas = new Dictionary<string, object>();

            AddColumn(campos, reglas, "registro_producion_documental_ID_REGISTRO_PRODUCION_DOCUMENTAL", model.IdRegistroProduccionDocumental);
            AddColumn(campos, reglas, "expediente_archivo_ID_EXPEDIENTE", model.IdExpediente);
            AddColumn(campos, reglas, "Nombre_documento", model.NombreDocumento);
            AddColumn(campos, reglas, "Tipologia_documental", model.TipologiaDocumental);
            AddColumn(campos, reglas, "fecha_declaracion_documento", model.FechaDeclaracionDocumento);
            AddColumn(campos, reglas, "fecha_incorporacion_documento", model.FechaIncorporacionDocumento);
            AddColumn(campos, reglas, "valor_huella", model.ValorHuella);
            AddColumn(campos, reglas, "Funcion_resumen", model.FuncionResumen);
            AddColumn(campos, reglas, "orden_documento_expedicion", model.OrdenDocumentoExpedicion);
            AddColumn(campos, reglas, "pagina_inicial", model.PaginaInicial);
            AddColumn(campos, reglas, "pagina_final", model.PaginaFinal);
            AddColumn(campos, reglas, "formato", model.Formato);
            AddColumn(campos, reglas, "dimension_kb", model.DimensionKb);
            AddColumn(campos, reglas, "origen", model.Origen);
            AddColumn(campos, reglas, "ruta_documento", model.RutaDocumento);
            AddColumn(campos, reglas, "numero_folios", model.NumeroFolios);
            AddColumn(campos, reglas, "segundo_nombre", model.SegundoNombre);

            var result = await _dapperCrudEngine.InsertBeginTrandAsync(
                new QueryOptions
                {
                    TableName = "ra_cert_indice_expediente",
                    DefaultAlias = string.Empty,
                    CampoParameterRegla = campos,
                    ReglasValidacionCampo = reglas
                },
                entity: new object(),
                Usuario: "StorageTransactionCoordinator",
                conn: connection,
                trans: transaction,
                returnKey: true,
                keyName: "id_cert_indice_expediente");

            if (!result.Success)
            {
                throw new StorageTransactionException(result.ErrorMessage);
            }

            var id = result.Data.FirstOrDefault();
            if (id <= 0)
            {
                throw new StorageTransactionException("No se obtuvo id válido al insertar índice electrónico");
            }

            _logger.LogInformation(
                "indice electronico insert OK idIndice={IdIndice} idExpediente={IdExpediente} idRegistroProduccion={IdRegistro}",
                id,
                model.IdExpediente,
                model.IdRegistroProduccionDocumental);

            return id;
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

        private static void ValidateModel(IndiceElectronicoInsertModel model)
        {
            if (model.IdRegistroProduccionDocumental <= 0)
            {
                throw new StorageTransactionException("IdRegistroProduccionDocumental inválido");
            }

            if (model.IdExpediente <= 0)
            {
                throw new StorageTransactionException("IdExpediente inválido");
            }

            if (string.IsNullOrWhiteSpace(model.NombreDocumento))
            {
                throw new StorageTransactionException("NombreDocumento requerido");
            }

            if (string.IsNullOrWhiteSpace(model.TipologiaDocumental))
            {
                throw new StorageTransactionException("TipologiaDocumental requerida");
            }

            if (model.NumeroFolios <= 0)
            {
                throw new StorageTransactionException("NumeroFolios inválido");
            }

            if (model.OrdenDocumentoExpedicion <= 0)
            {
                throw new StorageTransactionException("OrdenDocumentoExpedicion inválido");
            }

            if (model.PaginaInicial <= 0 || model.PaginaFinal <= 0 || model.PaginaFinal < model.PaginaInicial)
            {
                throw new StorageTransactionException("Rango de páginas inválido");
            }

            if (string.IsNullOrWhiteSpace(model.RutaDocumento))
            {
                throw new StorageTransactionException("RutaDocumento requerida");
            }

            if (string.IsNullOrWhiteSpace(model.ValorHuella))
            {
                throw new StorageTransactionException("ValorHuella requerido");
            }
        }
    }
}
