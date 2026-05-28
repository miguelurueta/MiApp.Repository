using System;
using System.Collections.Generic;
using MiApp.Models.Models.GestorDocumental.Common.Audit;
using MiApp.Models.Models.GestorDocumental.EliminarDocumento;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.EliminarDocumento
{
    public interface IStorageDeleteCompensationRepository
    {
        Task<bool> WriteEvidenceAsync(
            StorageDeleteCompensationEvidence evidence,
            string defaultDbAlias);
    }

    public sealed class StorageDeleteCompensationRepository : IStorageDeleteCompensationRepository
    {
        private readonly IDapperCrudEngine _engine;

        public StorageDeleteCompensationRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<bool> WriteEvidenceAsync(
            StorageDeleteCompensationEvidence evidence,
            string defaultDbAlias)
        {
            if (evidence == null)
            {
                throw new ArgumentNullException(nameof(evidence));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var failedFiles = evidence.FailedFiles == null
                ? string.Empty
                : string.Join(",", evidence.FailedFiles);

            var acciones = string.Join(
                "|",
                "DELETE_COMPENSATION",
                $"source={evidence.SourceModule}",
                $"gabinete={evidence.NombreGabinete}",
                $"errorCode={evidence.ErrorCode}",
                $"failed={failedFiles}");

            var campos = new List<CampoParameterRegla>();
            var reglas = new Dictionary<string, object>
            {
                ["REQUEST_ID"] = evidence.RequestId,
                ["ID_ALMACEN"] = evidence.IdAlmacen,
                ["ID_REGISTRO_PRODUCCION_DOCUMENTAL"] = evidence.IdRegistroProduccionDocumental.HasValue
                    ? evidence.IdRegistroProduccionDocumental.Value
                    : DBNull.Value,
                ["FASE_ERROR"] = "DELETE_PHYSICAL_POST_COMMIT",
                ["ACCIONES"] = acciones,
                ["RESULTADO"] = "PERSISTED",
                ["DURACION_MS"] = 0,
                ["FECHA_LOG"] = evidence.TimestampUtc
            };

            AddColumn(campos, "REQUEST_ID");
            AddColumn(campos, "ID_ALMACEN");
            AddColumn(campos, "ID_REGISTRO_PRODUCCION_DOCUMENTAL");
            AddColumn(campos, "FASE_ERROR");
            AddColumn(campos, "ACCIONES");
            AddColumn(campos, "RESULTADO");
            AddColumn(campos, "DURACION_MS");
            AddColumn(campos, "FECHA_LOG");

            var result = await _engine.InsertAsync(
                new QueryOptions
                {
                    TableName = "ra_log_sotorage_compensacion",
                    DefaultAlias = defaultDbAlias.Trim(),
                    CampoParameterRegla = campos,
                    ReglasValidacionCampo = reglas
                },
                new object(),
                "StorageDeleteCompensationRepository",
                false);

            return result != null && result.Success && (result.TotalRecords ?? 0) == 1;
        }

        private static void AddColumn(List<CampoParameterRegla> campos, string nombre)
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
        }
    }
}
