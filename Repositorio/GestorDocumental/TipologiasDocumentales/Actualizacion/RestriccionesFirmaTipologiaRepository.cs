using System.Data;
using System.Globalization;
using MiApp.Models.Models.GestorDocumental.TipologiasDocumentales.Actualizacion;
using MiApp.Repository.DataAccess;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.GestorDocumental.TipologiasDocumentales.Actualizacion;

/// <summary>Acredita las restricciones de firma del archivo actual dentro de la transacción de actualización.</summary>
public interface IRestriccionesFirmaTipologiaRepository
{
    /// <summary>Bloquea firmas actuales electrónicas/digitales y estados que no puedan acreditarse.</summary>
    /// <param name="documento">Documento e inventario existentes y acreditados, con sus flags actuales.</param>
    /// <param name="conexion">Conexión abierta del caso de uso.</param>
    /// <param name="transaccion">Transacción recibida que conserva las lecturas bloqueadas.</param>
    /// <param name="cancelacion">Cancelación antes y después de cada lectura.</param>
    /// <returns>Tarea completada solo si las fuentes necesarias acreditan ausencia de firma actual.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Documento firmado, relación incoherente o comprobación fallida.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    Task ComprobarDocumentoSinFirmasAsync(DocumentoInventarioTipologia documento,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion);
}

/// <summary>No interpreta el último certificado aislado ni un flag cero como ausencia de toda firma.</summary>
public sealed class RestriccionesFirmaTipologiaRepository : IRestriccionesFirmaTipologiaRepository
{
    private readonly IDapperCrudEngine _motor;
    private const string Operacion = "ComprobarDocumentoSinFirmas";

    /// <summary>Reutiliza el motor existente para leer identidad y estado, sin cambiar los servicios de firma.</summary>
    /// <param name="motor">Motor SQL sobre conexión/transacción recibidas.</param>
    public RestriccionesFirmaTipologiaRepository(IDapperCrudEngine motor)
    {
        _motor = motor;
    }

    /// <summary>Contrasta flags de gabinete/inventario, versión actual y registros electrónicos relacionados.</summary>
    /// <param name="documento">Identidad y flags leídos bajo la transacción por el resolutor propio.</param>
    /// <param name="conexion">Conexión abierta al alias documental.</param>
    /// <param name="transaccion">Transacción activa del coordinador, sin commit en este lector.</param>
    /// <param name="cancelacion">Cancelación comprobada antes y después del motor.</param>
    /// <returns>Tarea completada con ausencia acreditada de firma; no omite errores o referencias rotas.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Firma actual acreditada o estado no comprobable.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    public async Task ComprobarDocumentoSinFirmasAsync(DocumentoInventarioTipologia documento,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            if (documento is null || documento.Documento.IdDocumento <= 0 || documento.Inventario.IdRegistroProduccionDocumental <= 0)
                throw CrearRechazoFirma("TIPDOC-UPD-RELATION-INCONSISTENT");
            if (documento.Documento.EstadoFirmaDigital == 1 || documento.Inventario.EstadoFirmaDigital == 1)
                throw CrearRechazoFirma("TIPDOC-UPD-DOCUMENT-SIGNED");
            if (documento.Documento.EstadoFirmaDigital is not 0 || documento.Inventario.EstadoFirmaDigital is not 0)
                throw CrearRechazoFirma("TIPDOC-UPD-RESTRICTION-CHECK-FAILED");

            var firmas = await ConsultarFuentesFirmaAsync<RegistroFirmaTipologiaRow>(new QueryOptions
            {
                TableName = "ra_cert_registro_certificado_archivo",
                RawSelect = "id_registro_certificado_archivo AS IdRegistro, ra_cert_certificado_id_certificado AS IdCertificado, registro_producion_documental_ID_REGISTRO AS IdInventario, id_archivo AS IdDocumento, nombre_gabinete AS NombreGabinete, id_registro_version AS IdVersion",
                RawConditions = ["WHERE (registro_producion_documental_ID_REGISTRO = @inventario OR (id_archivo = @documento AND nombre_gabinete = @gabinete))"],
                RawParameters = new()
                {
                    ["inventario"] = documento.Inventario.IdRegistroProduccionDocumental,
                    ["documento"] = documento.Documento.IdDocumento, ["gabinete"] = documento.NombreGabinete
                }
            }, conexion, transaccion, cancelacion).ConfigureAwait(false);
            var versiones = await ConsultarFuentesFirmaAsync<VersionFirmaTipologiaRow>(new QueryOptions
            {
                TableName = "ra_ver_version_documento",
                RawSelect = "id_registro_version AS IdVersion, ID AS IdDocumento, nombre_gabinete AS NombreGabinete, ESTADO_ACTIVO_GABINETE AS EstadoActivo, ESTADO_ELIMINA_VERSION AS EstadoEliminado, ESTADO_FIRMA_DIGITAL AS EstadoFirmaDigital",
                Filters = new() { ["ID"] = documento.Documento.IdDocumento, ["nombre_gabinete"] = documento.NombreGabinete }
            }, conexion, transaccion, cancelacion).ConfigureAwait(false);
            var versionActual = ResolverVersionActual(documento, versiones);
            if (versionActual?.EstadoFirmaDigital == 1) throw CrearRechazoFirma("TIPDOC-UPD-DOCUMENT-SIGNED");
            if (versionActual is not null && versionActual.EstadoFirmaDigital is not 0)
                throw CrearRechazoFirma("TIPDOC-UPD-RESTRICTION-CHECK-FAILED");

            foreach (var firma in firmas)
            {
                ValidarIdentidadFirma(documento, firma);
                var certificados = await ConsultarFuentesFirmaAsync<CertificadoFirmaTipologiaRow>(new QueryOptions
                {
                    TableName = "ra_cert_certificado", RawSelect = "id_certificado AS IdCertificado",
                    Filters = new() { ["id_certificado"] = firma.IdCertificado!.Value }, Limit = 2
                }, conexion, transaccion, cancelacion).ConfigureAwait(false);
                if (certificados.Count != 1 || certificados[0].IdCertificado != firma.IdCertificado)
                    throw CrearRechazoFirma("TIPDOC-UPD-RELATION-INCONSISTENT");
                // La revocación del certificado no es evidencia de retirada de firma del documento.
                if (firma.IdVersion is null or 0) throw CrearRechazoFirma("TIPDOC-UPD-DOCUMENT-SIGNED");
                if (firma.IdVersion < 0 || versionActual is null || versiones.Count(x => x.IdVersion == firma.IdVersion) != 1)
                    throw CrearRechazoFirma("TIPDOC-UPD-RELATION-INCONSISTENT");
                if (firma.IdVersion == versionActual.IdVersion) throw CrearRechazoFirma("TIPDOC-UPD-DOCUMENT-SIGNED");
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (FalloActualizacionTipologiaException) { throw; }
        catch (Exception causa)
        {
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "restrictions", Operacion, causa,
                codigoTecnico: causa is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        }
    }

    /// <summary>Exige una versión actual inequívoca cuando existe historial, sin tratar una versión histórica como la actual.</summary>
    /// <param name="documento">Identidad acreditada del gabinete/documento.</param>
    /// <param name="versiones">Historial leído con bloqueo sobre el documento.</param>
    /// <returns>Versión actual única o null si el documento nunca tuvo registros de versión.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Identidades, estados o cardinalidad no permiten acreditar la versión actual.</exception>
    private static VersionFirmaTipologiaRow? ResolverVersionActual(DocumentoInventarioTipologia documento, IReadOnlyList<VersionFirmaTipologiaRow> versiones)
    {
        if (versiones.Count == 0) return null;
        if (versiones.Select(x => x.IdVersion).Distinct().Count() != versiones.Count
            || versiones.Any(x => x.IdVersion <= 0 || x.IdDocumento != documento.Documento.IdDocumento
                || !string.Equals(x.NombreGabinete, documento.NombreGabinete, StringComparison.OrdinalIgnoreCase)
                || x.EstadoActivo is not (0 or 1) || x.EstadoEliminado is not (0 or 1)
                || (x.EstadoActivo == 1 && x.EstadoEliminado != 0)))
            throw CrearRechazoFirma("TIPDOC-UPD-RELATION-INCONSISTENT");
        var actuales = versiones.Where(x => x.EstadoActivo == 1 && x.EstadoEliminado == 0).Take(2).ToArray();
        if (actuales.Length != 1) throw CrearRechazoFirma("TIPDOC-UPD-RESTRICTION-CHECK-FAILED");
        return actuales[0];
    }

    /// <summary>Comprueba que cada referencia disponible de la firma corresponde al mismo documento/inventario.</summary>
    /// <param name="documento">Identidad documental acreditada.</param>
    /// <param name="firma">Registro de firma obtenido por vínculo de inventario o por gabinete/documento.</param>
    /// <exception cref="FalloActualizacionTipologiaException">Hay referencias contradictorias o falta la identidad del certificado.</exception>
    private static void ValidarIdentidadFirma(DocumentoInventarioTipologia documento, RegistroFirmaTipologiaRow firma)
    {
        if (firma.IdRegistro <= 0 || firma.IdCertificado is not > 0
            || firma.IdInventario < 0 || firma.IdDocumento < 0
            || (firma.IdInventario is > 0 && firma.IdInventario != documento.Inventario.IdRegistroProduccionDocumental)
            || (firma.IdDocumento is > 0 && firma.IdDocumento != documento.Documento.IdDocumento)
            || (!string.IsNullOrWhiteSpace(firma.NombreGabinete)
                && !string.Equals(firma.NombreGabinete, documento.NombreGabinete, StringComparison.OrdinalIgnoreCase))
            || (firma.IdInventario != documento.Inventario.IdRegistroProduccionDocumental
                && (firma.IdDocumento != documento.Documento.IdDocumento || string.IsNullOrWhiteSpace(firma.NombreGabinete))))
            throw CrearRechazoFirma("TIPDOC-UPD-RELATION-INCONSISTENT");
    }

    /// <summary>Conserva los resultados fallidos y causas del proveedor sin consultar datos privados del certificado.</summary>
    /// <typeparam name="TFila">Proyección de identidad/estado de la fuente.</typeparam>
    /// <param name="consulta">Consulta fija con valores parametrizados.</param>
    /// <param name="conexion">Conexión abierta del caso de uso.</param>
    /// <param name="transaccion">Transacción que conserva los bloqueos.</param>
    /// <param name="cancelacion">Cancelación comprobada alrededor del motor existente.</param>
    /// <returns>Filas necesarias para comprobar estado e integridad, sin reducirlas al último registro.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">La fuente no pudo leerse de forma fiable.</exception>
    private async Task<IReadOnlyList<TFila>> ConsultarFuentesFirmaAsync<TFila>(QueryOptions consulta,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion) where TFila : class
    {
        cancelacion.ThrowIfCancellationRequested();
        consulta.LockMode = QueryLockMode.ForUpdate;
        var resultado = await _motor.GetAllBeginTransAsync<TFila>(consulta, conexion, transaccion, true).ConfigureAwait(false);
        cancelacion.ThrowIfCancellationRequested();
        if (!resultado.Success || resultado.Data is null)
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "restrictions", Operacion,
                resultado.Cause, resultado.ErrorMessage,
                resultado.Cause is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        return resultado.Data?.ToArray() ?? [];
    }

    /// <summary>Construye un rechazo de firma sin exponer identidades, contenido o causa cruda.</summary>
    /// <param name="codigo">Código funcional controlado del rechazo.</param>
    /// <returns>Fallo con etapa/operación controladas y diagnóstico desconocido sin inventar.</returns>
    private static FalloActualizacionTipologiaException CrearRechazoFirma(string codigo)
        => new(codigo, "restrictions", Operacion);
}
