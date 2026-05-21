using System.Text.RegularExpressions;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Documentos.FirmaElectronica
{
    public interface IFirmaElectronicaDocumentoRepository
    {
        Task<FirmaElectronicaDocumentoRepositoryRow?> GetLatestFirmaRegistroAsync(
            long idArchivo,
            string nombreGabinete,
            string defaultDbAlias);
    }

    public sealed class FirmaElectronicaDocumentoRepository : IFirmaElectronicaDocumentoRepository
    {
        private static readonly Regex SqlIdentifierRegex = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _engine;

        public FirmaElectronicaDocumentoRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<FirmaElectronicaDocumentoRepositoryRow?> GetLatestFirmaRegistroAsync(
            long idArchivo,
            string nombreGabinete,
            string defaultDbAlias)
        {
            try
            {
                if (idArchivo <= 0)
                {
                    throw new ArgumentException("IdArchivo invalido", nameof(idArchivo));
                }

                if (string.IsNullOrWhiteSpace(nombreGabinete))
                {
                    throw new ArgumentException("NombreGabinete requerido", nameof(nombreGabinete));
                }

                var gabinete = nombreGabinete.Trim();
                if (!SqlIdentifierRegex.IsMatch(gabinete))
                {
                    throw new ArgumentException("NombreGabinete invalido", nameof(nombreGabinete));
                }

                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
                }

                var result = await _engine.GetAllAsync<FirmaElectronicaDocumentoRepositoryRow>(
                    new QueryOptions
                    {
                        TableName = "ra_cert_registro_certificado_archivo",
                        DefaultAlias = defaultDbAlias.Trim(),
                        Columns =
                        [
                            "id_registro_certificado_archivo AS IdRegistroCertificadoArchivo",
                            "ra_cert_certificado_id_certificado AS IdCertificado"
                        ],
                        Filters = new Dictionary<string, object>
                        {
                            ["id_archivo"] = idArchivo,
                            ["nombre_gabinete"] = gabinete
                        },
                        OrderByFields =
                        [
                            new OrderByField
                            {
                                Column = "id_registro_certificado_archivo",
                                Direction = "DESC"
                            }
                        ],
                        Limit = 1
                    });

                if (result == null || !result.Success)
                {
                    throw new InvalidOperationException(result?.ErrorMessage ?? "Sin respuesta del motor de datos");
                }

                return result.Data.FirstOrDefault();
            }
            catch (Exception ex) when (ex is not ArgumentException)
            {
                throw new InvalidOperationException($"GetLatestFirmaRegistroAsync error: {ex.Message}", ex);
            }
        }
    }

    public sealed class FirmaElectronicaDocumentoRepositoryRow
    {
        public long IdRegistroCertificadoArchivo { get; set; }
        public long IdCertificado { get; set; }
    }
}
