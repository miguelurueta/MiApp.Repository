using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.GabineteMetadata
{
    public interface IStorageGabineteMetadataRepository
    {
        Task<IReadOnlyList<GabineteFieldMetadata>> GetFieldsAsync(
            string nombreGabinete,
            string alias);
    }

    public sealed class StorageGabineteMetadataRepository : IStorageGabineteMetadataRepository
    {
        private readonly IDapperCrudEngine _engine;

        public StorageGabineteMetadataRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<IReadOnlyList<GabineteFieldMetadata>> GetFieldsAsync(
            string nombreGabinete,
            string alias)
        {
            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new InvalidOperationException("Nombre de gabinete requerido");
            }

            var query = new QueryOptions
            {
                TableName = "DETALLE_GABIENETE",
                DefaultAlias = alias,
                Columns =
                [
                    "CAMPO AS FieldName",
                    "SISTEMA AS RequiredFlag",
                    "IDENTI AS Orden"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["GABINETE"] = nombreGabinete.Trim(),
                    ["VISIBLE"] = 1
                },
                OrderByFields =
                [
                    new OrderByField { Column = "IDENTI", Direction = "ASC" }
                ]
            };

            var result = await _engine.GetAllAsync<GabineteFieldRow>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            var rows = result.Data?.ToList() ?? [];
            return rows
                .Where(r => !string.IsNullOrWhiteSpace(r.FieldName))
                .Select(r => new GabineteFieldMetadata
                {
                    FieldName = r.FieldName.Trim(),
                    IsRequired = r.RequiredFlag == 1,
                    Orden = r.Orden
                })
                .ToList();
        }

        private sealed class GabineteFieldRow
        {
            public string FieldName { get; init; } = string.Empty;
            public int RequiredFlag { get; init; }
            public int Orden { get; init; }
        }
    }
}
