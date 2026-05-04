using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Extension
{
    public interface IStorageExtensionRepository
    {
        Task<string?> GetExtensionAsync(int tipoDocumento, string alias);
    }

    public sealed class StorageExtensionRepository : IStorageExtensionRepository
    {
        private readonly IDapperCrudEngine _engine;

        public StorageExtensionRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<string?> GetExtensionAsync(int tipoDocumento, string alias)
        {
            if (tipoDocumento <= 0)
            {
                throw new InvalidOperationException("TipoDocumento inválido");
            }

            var query = new QueryOptions
            {
                TableName = "DA_EXTENSION",
                DefaultAlias = alias,
                Columns = ["ESTENSION AS ExtensionValue"],
                Filters = new Dictionary<string, object>
                {
                    ["ESTADO_NORMAL"] = tipoDocumento,
                    ["ESTADO_ADJUNTO"] = tipoDocumento,
                    ["ESTADO_LINK"] = tipoDocumento
                },
                UseOrOperator = true,
                Limit = 1
            };

            var result = await _engine.GetAllAsync<ExtensionRow>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data?.FirstOrDefault()?.ExtensionValue?.Trim();
        }

        private sealed class ExtensionRow
        {
            public string? ExtensionValue { get; init; }
        }
    }
}
