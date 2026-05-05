using System.Linq;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Physical;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.StorageRoute
{
    public interface IStorageRouteRepository
    {
        Task<StorageRouteModel?> GetRouteAsync(string nombreGabinete, string defaultDbAlias);
    }

    public sealed class StorageRouteRepository : IStorageRouteRepository
    {
        private readonly IDapperCrudEngine _engine;

        public StorageRouteRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<StorageRouteModel?> GetRouteAsync(string nombreGabinete, string defaultDbAlias)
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
                TableName = "system1rut",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "gabinete AS NombreGabinete",
                    "ruta_gabi AS RutaAlmacenamiento"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["gabinete"] = nombreGabinete.Trim(),
                    ["tipo_rut"] = 1,
                    ["est_rut"] = 1
                },
                Limit = 1
            };

            var result = await _engine.GetAllAsync<StorageRouteModel>(query);

            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }
    }
}
