using MiApp.Repository.DataAccess;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Extension
{
    public interface IStorageExtensionRepository
    {
        Task<StorageExtensionClassificationModel?> GetByExtensionAsync(string extension, string alias);
    }

    public sealed class StorageExtensionRepository : IStorageExtensionRepository
    {
        private readonly IDapperCrudEngine _engine;

        public StorageExtensionRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<StorageExtensionClassificationModel?> GetByExtensionAsync(string extension, string alias)
        {
            var (withoutDot, withDot) = NormalizeLookupVariants(extension);
            if (string.IsNullOrWhiteSpace(withoutDot))
            {
                throw new InvalidOperationException("Extensión inválida");
            }

            var row = await QueryFirstByExtensionAsync(withDot, alias)
                ?? await QueryFirstByExtensionAsync(withoutDot, alias);
            if (row == null)
            {
                return null;
            }

            if (!row.EstadoNormal.HasValue || !row.EstadoAdjunto.HasValue || !row.EstadoLink.HasValue)
            {
                throw new InvalidOperationException($"Fila DA_EXTENSION incompleta para ESTENSION='{row.ExtensionValue}'");
            }

            return new StorageExtensionClassificationModel
            {
                ExtensionNormalizada = NormalizeForFileName(row.ExtensionValue ?? withDot),
                EstadoNormal = row.EstadoNormal.Value,
                EstadoAdjunto = row.EstadoAdjunto.Value,
                EstadoLink = row.EstadoLink.Value
            };
        }

        private sealed class ExtensionRow
        {
            public string? ExtensionValue { get; init; }
            public int? EstadoNormal { get; init; }
            public int? EstadoAdjunto { get; init; }
            public int? EstadoLink { get; init; }
        }

        private async Task<ExtensionRow?> QueryFirstByExtensionAsync(string extensionCandidate, string alias)
        {
            var query = new QueryOptions
            {
                TableName = "DA_EXTENSION",
                DefaultAlias = alias,
                Columns =
                [
                    "ESTENSION AS ExtensionValue",
                    "ESTADO_NORMAL AS EstadoNormal",
                    "ESTADO_ADJUNTO AS EstadoAdjunto",
                    "ESTADO_LINK AS EstadoLink"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["ESTENSION"] = extensionCandidate
                },
                Limit = 1
            };

            var result = await _engine.GetAllAsync<ExtensionRow>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data?.FirstOrDefault();
        }

        private static (string WithoutDot, string WithDot) NormalizeLookupVariants(string extension)
        {
            var value = extension?.Trim() ?? string.Empty;
            if (value.StartsWith("."))
            {
                value = value[1..];
            }

            value = value.ToUpperInvariant();
            return (value, "." + value);
        }

        private static string NormalizeForFileName(string extension)
        {
            var value = extension?.Trim() ?? string.Empty;
            if (!value.StartsWith("."))
            {
                value = "." + value;
            }

            return value.ToLowerInvariant();
        }
    }
}
