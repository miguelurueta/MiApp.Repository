using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Descriptors
{
    public interface IStorageDescriptorCatalogRepository
    {
        Task<string?> GetNombreAreaAsync(int idArea, IDbConnection connection, IDbTransaction transaction);
        Task<string?> GetNombreSerieAsync(int idSerie, int? idArea, IDbConnection connection, IDbTransaction transaction);
        Task<string?> GetNombreSubSerieAsync(int idSubSerie, int? idSerie, IDbConnection connection, IDbTransaction transaction);
        Task<string?> GetDescripcionTipoDocumentoAsync(int idTipoDocumento, int? idSubSerie, IDbConnection connection, IDbTransaction transaction);
        Task<(string? ClaseDocumento, string? UnidadConserva)> GetClaseYUnidadAsync(int idClaseDocumento, IDbConnection connection, IDbTransaction transaction);
        Task<string?> GetNombreExpedienteAsync(int idExpediente, IDbConnection connection, IDbTransaction transaction);
    }

    public sealed class StorageDescriptorCatalogRepository : IStorageDescriptorCatalogRepository
    {
        private readonly IDapperCrudEngine _engine;

        public StorageDescriptorCatalogRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<string?> GetNombreAreaAsync(int idArea, IDbConnection connection, IDbTransaction transaction)
        {
            if (idArea <= 0)
            {
                return null;
            }

            var row = await GetFirstAsync<AreaRow>(
                "areas_depart_radicacion",
                new Dictionary<string, object> { ["Codigo_Area"] = idArea },
                ["Nombre_Area AS Nombre"],
                connection,
                transaction);

            return Normalize(row?.Nombre);
        }

        public async Task<string?> GetNombreSerieAsync(int idSerie, int? idArea, IDbConnection connection, IDbTransaction transaction)
        {
            if (idSerie <= 0)
            {
                return null;
            }

            var filters = new Dictionary<string, object> { ["Id_Series"] = idSerie };
            if (idArea.HasValue && idArea.Value > 0)
            {
                filters["Areas_Depart_Radicacion_Codigo_Area"] = idArea.Value;
            }

            var row = await GetFirstAsync<SerieRow>(
                "series_documentales",
                filters,
                ["Nombre_Serie AS Nombre"],
                connection,
                transaction);

            return Normalize(row?.Nombre);
        }

        public async Task<string?> GetNombreSubSerieAsync(int idSubSerie, int? idSerie, IDbConnection connection, IDbTransaction transaction)
        {
            if (idSubSerie <= 0)
            {
                return null;
            }

            var filters = new Dictionary<string, object> { ["Id_SubSeries"] = idSubSerie };
            if (idSerie.HasValue && idSerie.Value > 0)
            {
                filters["Series_Documentales_Id_Series"] = idSerie.Value;
            }

            var row = await GetFirstAsync<SubSerieRow>(
                "subseries_documentales",
                filters,
                ["Nombre_Subserie AS Nombre"],
                connection,
                transaction);

            return Normalize(row?.Nombre);
        }

        public async Task<string?> GetDescripcionTipoDocumentoAsync(int idTipoDocumento, int? idSubSerie, IDbConnection connection, IDbTransaction transaction)
        {
            if (idTipoDocumento <= 0)
            {
                return null;
            }

            var filters = new Dictionary<string, object> { ["Id_Tipos_Doc_SubSeries"] = idTipoDocumento };
            if (idSubSerie.HasValue && idSubSerie.Value > 0)
            {
                filters["SubSeries_Documentales_Id_SubSeries"] = idSubSerie.Value;
            }

            var row = await GetFirstAsync<TipoDocumentoRow>(
                "tipos_doc_subseries",
                filters,
                ["Descripcion_Documento AS Descripcion"],
                connection,
                transaction);

            var descripcion = Normalize(row?.Descripcion);
            if (!string.IsNullOrWhiteSpace(descripcion))
            {
                return descripcion;
            }

            if (idSubSerie.HasValue && idSubSerie.Value > 0)
            {
                row = await GetFirstAsync<TipoDocumentoRow>(
                    "tipos_doc_subseries",
                    new Dictionary<string, object> { ["Id_Tipos_Doc_SubSeries"] = idTipoDocumento },
                    ["Descripcion_Documento AS Descripcion"],
                    connection,
                    transaction);

                descripcion = Normalize(row?.Descripcion);
                if (!string.IsNullOrWhiteSpace(descripcion))
                {
                    return descripcion;
                }
            }

            var filtersByConsecutivo = new Dictionary<string, object>
            {
                ["Consecutivo_Tip_Doc"] = idTipoDocumento.ToString(CultureInfo.InvariantCulture)
            };
            if (idSubSerie.HasValue && idSubSerie.Value > 0)
            {
                filtersByConsecutivo["SubSeries_Documentales_Id_SubSeries"] = idSubSerie.Value;
            }

            row = await GetFirstAsync<TipoDocumentoRow>(
                "tipos_doc_subseries",
                filtersByConsecutivo,
                ["Descripcion_Documento AS Descripcion"],
                connection,
                transaction);

            descripcion = Normalize(row?.Descripcion);
            if (!string.IsNullOrWhiteSpace(descripcion))
            {
                return descripcion;
            }

            if (idSubSerie.HasValue && idSubSerie.Value > 0)
            {
                row = await GetFirstAsync<TipoDocumentoRow>(
                    "tipos_doc_subseries",
                    new Dictionary<string, object>
                    {
                        ["Consecutivo_Tip_Doc"] = idTipoDocumento.ToString(CultureInfo.InvariantCulture)
                    },
                    ["Descripcion_Documento AS Descripcion"],
                    connection,
                    transaction);

                descripcion = Normalize(row?.Descripcion);
                if (!string.IsNullOrWhiteSpace(descripcion))
                {
                    return descripcion;
                }
            }

            var rowRa = await GetFirstAsync<RaTipoDocumentoRow>(
                "ra_tipo_documento",
                new Dictionary<string, object> { ["ID_TIPO_DOCUMENTO"] = idTipoDocumento },
                ["DOCUMENTO AS Descripcion"],
                connection,
                transaction);

            return Normalize(rowRa?.Descripcion);
        }

        public async Task<(string? ClaseDocumento, string? UnidadConserva)> GetClaseYUnidadAsync(int idClaseDocumento, IDbConnection connection, IDbTransaction transaction)
        {
            if (idClaseDocumento <= 0)
            {
                return (null, null);
            }

            var row = await GetFirstAsync<ClaseUnidadRow>(
                "ra_tipo_documento",
                new Dictionary<string, object> { ["ID_TIPO_DOCUMENTO"] = idClaseDocumento },
                ["DOCUMENTO AS ClaseDocumento", "UNIDAD_CONSERVA AS UnidadConserva"],
                connection,
                transaction);

            return (Normalize(row?.ClaseDocumento), Normalize(row?.UnidadConserva));
        }

        public async Task<string?> GetNombreExpedienteAsync(int idExpediente, IDbConnection connection, IDbTransaction transaction)
        {
            if (idExpediente <= 0)
            {
                return null;
            }

            var row = await GetFirstAsync<ExpedienteRow>(
                "expediente_archivo",
                new Dictionary<string, object> { ["ID_EXPEDIENTE"] = idExpediente },
                ["CODIGO_UNICO AS CodigoUnico"],
                connection,
                transaction);

            return Normalize(row?.CodigoUnico);
        }

        private async Task<T?> GetFirstAsync<T>(
            string tableName,
            Dictionary<string, object> filters,
            List<string> columns,
            IDbConnection connection,
            IDbTransaction transaction) where T : class
        {
            var result = await _engine.GetAllBeginTransAsync<T>(
                new QueryOptions
                {
                    TableName = tableName,
                    DefaultAlias = string.Empty,
                    Columns = columns,
                    Filters = filters,
                    Limit = 1
                },
                connection,
                transaction,
                false);

            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }

        private static string? Normalize(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private sealed class AreaRow
        {
            public string? Nombre { get; init; }
        }

        private sealed class SerieRow
        {
            public string? Nombre { get; init; }
        }

        private sealed class SubSerieRow
        {
            public string? Nombre { get; init; }
        }

        private sealed class TipoDocumentoRow
        {
            public string? Descripcion { get; init; }
        }

        private sealed class RaTipoDocumentoRow
        {
            public string? Descripcion { get; init; }
        }

        private sealed class ClaseUnidadRow
        {
            public string? ClaseDocumento { get; init; }
            public string? UnidadConserva { get; init; }
        }

        private sealed class ExpedienteRow
        {
            public string? CodigoUnico { get; init; }
        }
    }
}
