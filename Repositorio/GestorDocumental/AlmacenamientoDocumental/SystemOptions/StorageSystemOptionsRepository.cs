using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Physical;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Metadata;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Inventario;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Expediente;
using System.Linq;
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
