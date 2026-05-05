using System.Linq;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.SystemOptions
{
    public interface IStorageSystemOptionsRepository
    {
        Task<StorageSystemOptionsModel?> GetOptionsAsync(string nombreGabinete, string defaultDbAlias);
    }

    public sealed class StorageSystemOptionsRepository : IStorageSystemOptionsRepository
    {
        private readonly IDapperCrudEngine _engine;

        public StorageSystemOptionsRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<StorageSystemOptionsModel?> GetOptionsAsync(string nombreGabinete, string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var query = new QueryOptions
            {
                TableName = "system1",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "nombre AS NombreGabinete",
                    "INVENTARIO_DOCUMENTAL AS AplicaInventarioDocumental",
                    "APLICA_TRD AS AplicaTablaRetencion",
                    "ASIGNA_UNIDAD AS AplicaUnidadConservacion"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["nombre"] = nombreGabinete.Trim()
                },
                Limit = 1
            };

            var result = await _engine.GetAllAsync<StorageSystemOptionsModel>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }
    }
}
