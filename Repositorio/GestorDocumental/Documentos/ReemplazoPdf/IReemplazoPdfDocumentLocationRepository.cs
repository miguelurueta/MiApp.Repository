using System.Text.RegularExpressions;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Exceptions;
using MiApp.Models.Models.GestorDocumental.Documentos.ReemplazoPdf;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Documentos.ReemplazoPdf
{
    public interface IReemplazoPdfDocumentLocationRepository
    {
        Task<StorageDocumentLocationModel?> GetLocationByIdAsync(
            string nombreGabinete,
            long idDocumento,
            string defaultDbAlias);
    }

    public sealed class ReemplazoPdfDocumentLocationRepository : IReemplazoPdfDocumentLocationRepository
    {
        private static readonly Regex SqlIdentifierRegex = new("^[a-zA-Z0-9_]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _engine;

        public ReemplazoPdfDocumentLocationRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<StorageDocumentLocationModel?> GetLocationByIdAsync(
            string nombreGabinete,
            long idDocumento,
            string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(nombreGabinete))
                {
                    throw new StorageTransactionException("NombreGabinete requerido");
                }

                if (!SqlIdentifierRegex.IsMatch(nombreGabinete))
                {
                    throw new StorageTransactionException("NombreGabinete inválido");
                }

                if (idDocumento <= 0)
                {
                    throw new StorageTransactionException("IdDocumento inválido");
                }

                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    throw new StorageTransactionException("DefaultDbAlias requerido");
                }

                var result = await _engine.GetAllAsync<StorageDocumentLocationModel>(
                    new QueryOptions
                    {
                        TableName = nombreGabinete.Trim(),
                        DefaultAlias = defaultDbAlias.Trim(),
                        Columns =
                        [
                            "ID AS IdAlmacen",
                            "DISC AS Disco",
                            "IDEX AS Carpeta",
                            "PAG AS Paginas",
                            "DBT AS TipoDocumentoEstado",
                            "TIPODOCUMENTO AS TipoDocumento"
                        ],
                        Filters = new Dictionary<string, object>
                        {
                            ["ID"] = idDocumento
                        },
                        Limit = 1
                    });

                if (!result.Success)
                {
                    throw new StorageTransactionException(result.ErrorMessage);
                }

                return result.Data.FirstOrDefault();
            }
            catch (StorageTransactionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new StorageTransactionException($"GetLocationByIdAsync error: {ex.Message}");
            }
        }
    }
}
