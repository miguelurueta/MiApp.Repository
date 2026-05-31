using System.Linq;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Physical;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.StorageRoute
{
    public interface IStorageRouteRepository
    {
        Task<StorageRouteModel?> GetRouteAsync(string nombreGabinete, string defaultDbAlias);
        Task<IReadOnlyList<StorageRouteModel>> GetRoutesAsync(string nombreGabinete, string defaultDbAlias);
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
            var result = await _engine.GetAllAsync<StorageRouteModel>(BuildRouteQuery(nombreGabinete, defaultDbAlias, limit: 1));

            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<IReadOnlyList<StorageRouteModel>> GetRoutesAsync(string nombreGabinete, string defaultDbAlias)
        {
            var result = await _engine.GetAllAsync<StorageRouteModel>(BuildRouteQuery(nombreGabinete, defaultDbAlias, limit: null));

            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.ToList();
        }

        private static QueryOptions BuildRouteQuery(string nombreGabinete, string defaultDbAlias, int? limit)
        {
            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            return new QueryOptions
            {
                TableName = "system1rut",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "gabinete AS NombreGabinete",
                    "ruta_gabi AS RutaAlmacenamiento",
                    "orden_rut AS OrdenRuta",
                    "IDRUT AS IdRuta"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["gabinete"] = nombreGabinete.Trim(),
                    ["tipo_rut"] = 1,
                    ["est_rut"] = 1
                },
                OrderByFields =
                [
                    new OrderByField { Column = "orden_rut", Direction = "ASC" },
                    new OrderByField { Column = "IDRUT", Direction = "ASC" }
                ],
                Limit = limit
            };
        }
    }
}
