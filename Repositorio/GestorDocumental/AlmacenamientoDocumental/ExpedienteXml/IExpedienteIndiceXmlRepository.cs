using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.ExpedienteXml;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.ExpedienteXml
{
    public interface IExpedienteIndiceXmlRepository
    {
        Task<ExpedienteIndiceXmlRouteModel?> GetXmlRouteAsync(int idExpediente, string defaultDbAlias);
    }

    public sealed class ExpedienteIndiceXmlRepository : IExpedienteIndiceXmlRepository
    {
        private readonly IDapperCrudEngine _engine;

        public ExpedienteIndiceXmlRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<ExpedienteIndiceXmlRouteModel?> GetXmlRouteAsync(int idExpediente, string defaultDbAlias)
        {
            if (idExpediente <= 0)
            {
                throw new ArgumentException("IdExpediente inválido", nameof(idExpediente));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var query = new QueryOptions
            {
                TableName = "ra_ruta_expediente",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "DISCO AS Disco",
                    "RUTA AS Ruta"
                ],
                Limit = 1
            };

            var result = await _engine.GetAllAsync<ExpedienteIndiceXmlRouteRow>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            var row = result.Data.FirstOrDefault();
            if (row == null || string.IsNullOrWhiteSpace(row.Ruta))
            {
                return null;
            }

            var disco = ZeroFill(row.Disco?.Trim() ?? string.Empty, 9);
            var expediente = ZeroFill(idExpediente.ToString(), 9);
            var rutaBase = row.Ruta.Trim().Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);

            var rutaDisco = Path.Combine(rutaBase, disco);
            var rutaXml = Path.Combine(rutaDisco, expediente + ".xml");

            return new ExpedienteIndiceXmlRouteModel
            {
                IdExpediente = idExpediente,
                RutaArchivoXml = Path.GetFullPath(rutaXml)
            };
        }

        private static string ZeroFill(string value, int len)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return new string('0', len);
            }

            var normalized = value.Trim();
            return normalized.Length >= len
                ? normalized
                : normalized.PadLeft(len, '0');
        }

        private sealed class ExpedienteIndiceXmlRouteRow
        {
            public string? Disco { get; init; }
            public string? Ruta { get; init; }
        }
    }
}
