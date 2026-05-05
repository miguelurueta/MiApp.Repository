using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.Expediente;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Expediente
{
    public interface IClaseDocumentoLegacyRepository
    {
        Task<UnidadConservaTipoEnum> GetUnidadConservaTipoAsync(int idClaseDocumento, string defaultDbAlias);
    }

    public sealed class ClaseDocumentoLegacyRepository : IClaseDocumentoLegacyRepository
    {
        private readonly IDapperCrudEngine _engine;

        public ClaseDocumentoLegacyRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<UnidadConservaTipoEnum> GetUnidadConservaTipoAsync(int idClaseDocumento, string defaultDbAlias)
        {
            if (idClaseDocumento <= 0)
            {
                throw new ArgumentException("IdClaseDocumento requerido", nameof(idClaseDocumento));
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var query = new QueryOptions
            {
                TableName = "ra_tipo_documento",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "UNIDAD_CONSERVA AS UnidadConserva"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["ID_TIPO_DOCUMENTO"] = idClaseDocumento
                },
                Limit = 1
            };

            var result = await _engine.GetAllAsync<ClaseDocumentoLegacyRow>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            var unidad = result.Data.FirstOrDefault()?.UnidadConserva;
            if (string.IsNullOrWhiteSpace(unidad))
            {
                return UnidadConservaTipoEnum.Ninguna;
            }

            return unidad.Trim().ToUpperInvariant() switch
            {
                "DIGITALIZADO" => UnidadConservaTipoEnum.Digitalizado,
                "ELECTRONICO" => UnidadConservaTipoEnum.Electronico,
                _ => UnidadConservaTipoEnum.Ninguna
            };
        }

        private sealed class ClaseDocumentoLegacyRow
        {
            public string? UnidadConserva { get; init; }
        }
    }
}
