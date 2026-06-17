using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Physical;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Metadata;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Inventario;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Expediente;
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

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.GabineteMetadata
{
    public interface IStorageGabineteMetadataRepository
    {
        Task<IReadOnlyList<GabineteFieldMetadata>> GetFieldsAsync(
            string nombreGabinete,
            string alias);

        Task<IReadOnlyList<GabineteFieldMetadata>> GetIndexableFieldsAsync(
            string nombreGabinete,
            string alias);

        Task<IReadOnlyList<GabineteFieldMetadata>> GetVisibleFieldsAsync(
            string nombreGabinete,
            string alias);

        Task<IReadOnlyList<StoragePhysicalColumnMetadata>> GetPhysicalColumnsAsync(
            string nombreTabla,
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
            return await GetIndexableFieldsAsync(nombreGabinete, alias);
        }

        public async Task<IReadOnlyList<GabineteFieldMetadata>> GetIndexableFieldsAsync(
            string nombreGabinete,
            string alias)
        {
            return await GetFieldsCoreAsync(nombreGabinete, alias, visibleOnly: false);
        }

        public async Task<IReadOnlyList<GabineteFieldMetadata>> GetVisibleFieldsAsync(
            string nombreGabinete,
            string alias)
        {
            return await GetFieldsCoreAsync(nombreGabinete, alias, visibleOnly: true);
        }

        private async Task<IReadOnlyList<GabineteFieldMetadata>> GetFieldsCoreAsync(
            string nombreGabinete,
            string alias,
            bool visibleOnly)
        {
            if (string.IsNullOrWhiteSpace(nombreGabinete))
            {
                throw new InvalidOperationException("Nombre de gabinete requerido");
            }

            var hasIsRequiredBackend = await HasIsRequiredBackendColumnAsync(alias);

            var query = new QueryOptions
            {
                TableName = "DETALLE_GABIENETE",
                DefaultAlias = alias,
                Columns =
                [
                    "CAMPO AS FieldName",
                    "TIPO AS DeclaredType",
                    "ESTADO AS Estado",
                    "CAMPO_ENABLE_DISABLE AS UiEnableFlag",
                    "IDENTI AS Orden"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["GABINETE"] = nombreGabinete.Trim()
                },
                OrderByFields =
                [
                    new OrderByField { Column = "IDENTI", Direction = "ASC" }
                ]
            };

            if (hasIsRequiredBackend)
            {
                query.Columns.Add("IS_REQUIRED_BACKEND AS RequiredBackendFlag");
            }

            if (visibleOnly)
            {
                query.Filters["VISIBLE"] = 1;
            }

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
                    DeclaredType = r.DeclaredType?.Trim() ?? string.Empty,
                    IsRequired = hasIsRequiredBackend
                        ? r.RequiredBackendFlag.GetValueOrDefault() == 1
                        : r.Estado.GetValueOrDefault() == 0,
                    IsUiEnabled = r.UiEnableFlag.GetValueOrDefault(1) == 1,
                    Orden = r.Orden.GetValueOrDefault()
                })
                .ToList();
        }

        public async Task<IReadOnlyList<StoragePhysicalColumnMetadata>> GetPhysicalColumnsAsync(
            string nombreTabla,
            string alias)
        {
            if (string.IsNullOrWhiteSpace(nombreTabla))
            {
                return [];
            }

            var query = new QueryOptions
            {
                TableName = "INFORMATION_SCHEMA.COLUMNS",
                DefaultAlias = alias,
                Columns =
                [
                    "COLUMN_NAME AS ColumnName",
                    "DATA_TYPE AS DataType",
                    "CHARACTER_MAXIMUM_LENGTH AS CharacterMaximumLength"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["TABLE_NAME"] = nombreTabla.Trim()
                },
                RawConditions =
                [
                    "AND TABLE_SCHEMA = DATABASE()"
                ]
            };

            var result = await _engine.GetAllAsync<PhysicalColumnRow>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            var rows = result.Data?.ToList() ?? [];
            return rows
                .Where(r => !string.IsNullOrWhiteSpace(r.ColumnName))
                .Select(r => new StoragePhysicalColumnMetadata
                {
                    ColumnName = r.ColumnName.Trim(),
                    DataType = r.DataType?.Trim() ?? string.Empty,
                    MaxLength = r.CharacterMaximumLength.HasValue
                        ? (int?)Math.Min(int.MaxValue, r.CharacterMaximumLength.Value)
                        : null
                })
                .ToList();
        }

        private async Task<bool> HasIsRequiredBackendColumnAsync(string alias)
        {
            var query = new QueryOptions
            {
                TableName = "INFORMATION_SCHEMA.COLUMNS",
                DefaultAlias = alias,
                Columns =
                [
                    "COUNT(*) AS Total"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["TABLE_NAME"] = "DETALLE_GABIENETE",
                    ["COLUMN_NAME"] = "IS_REQUIRED_BACKEND"
                },
                RawConditions =
                [
                    "AND TABLE_SCHEMA = DATABASE()"
                ]
            };

            var result = await _engine.GetAllAsync<CountRow>(query);
            if (!result.Success)
            {
                return false;
            }

            return (result.Data?.FirstOrDefault()?.Total ?? 0) > 0;
        }

        private sealed class GabineteFieldRow
        {
            public string FieldName { get; init; } = string.Empty;
            public string? DeclaredType { get; init; }
            public int? Estado { get; init; }
            public int? UiEnableFlag { get; init; }
            public int? RequiredBackendFlag { get; init; }
            public int? Orden { get; init; }
        }

        private sealed class CountRow
        {
            public int Total { get; init; }
        }

        private sealed class PhysicalColumnRow
        {
            public string ColumnName { get; init; } = string.Empty;
            public string? DataType { get; init; }
            public long? CharacterMaximumLength { get; init; }
        }
    }
}
