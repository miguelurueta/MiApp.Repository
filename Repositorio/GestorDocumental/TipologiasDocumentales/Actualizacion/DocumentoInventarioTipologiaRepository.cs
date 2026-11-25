using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using MiApp.Models.Models.GestorDocumental.TipologiasDocumentales.Actualizacion;
using MiApp.Repository.DataAccess;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.GestorDocumental.TipologiasDocumentales.Actualizacion;

/// <summary>Exige documento e inventario existentes dentro del gabinete/contexto acreditados por el caso de uso.</summary>
public interface IDocumentoInventarioTipologiaRepository
{
    /// <summary>Valida metadatos del gabinete y bloquea ambos registros, sin crearlos ni reparar relaciones ausentes.</summary>
    /// <param name="nombreGabineteAutorizado">Nombre canónico obtenido de configuración después de autorizar el recurso.</param>
    /// <param name="idDocumento">ID positivo del documento solicitado dentro de ese contexto.</param>
    /// <param name="radicadoAutorizado">Identidad canónica que debe coincidir con ENLASE.</param>
    /// <param name="conexion">Conexión abierta al alias documental acreditado por servidor.</param>
    /// <param name="transaccion">Transacción recibida; mantiene bloqueos hasta la decisión del coordinador.</param>
    /// <param name="cancelacion">Cancelación comprobada alrededor de cada lectura.</param>
    /// <returns>Documento/inventario únicos y metadatos del gabinete; no acredita firmas ni expedientes.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Metadatos inválidos, registros ausentes/múltiples o lectura fallida.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    Task<DocumentoInventarioTipologia> ResolverDocumentoInventarioAsync(string nombreGabineteAutorizado,
        long idDocumento, string radicadoAutorizado, IDbConnection conexion, IDbTransaction transaccion,
        CancellationToken cancelacion);
}

/// <summary>Construye consultas dinámicas solo después de validar identificador, registro system1 y esquema físico.</summary>
public sealed class DocumentoInventarioTipologiaRepository : IDocumentoInventarioTipologiaRepository
{
    private readonly IDapperCrudEngine _motor;
    private const string Operacion = "ResolverDocumentoInventario";
    private static readonly HashSet<string> ColumnasNumericas = new(StringComparer.OrdinalIgnoreCase)
    { "ID", "ID_AREA", "ID_SERIE", "ID_SUB_SERIE", "ID_TIPODOCUMENTO", "ESTADO_FIRMA_DIGITAL" };
    private static readonly HashSet<string> ColumnasTexto = new(StringComparer.OrdinalIgnoreCase)
    { "ENLASE", "NOMBRESERIE", "NOMBRESUBSERIE", "TIPODOCUMENTO" };

    /// <summary>Reutiliza consultas parametrizadas del motor sin modificar sus contratos ni almacenamiento.</summary>
    /// <param name="motor">Motor SQL existente con lecturas sobre la transacción recibida.</param>
    public DocumentoInventarioTipologiaRepository(IDapperCrudEngine motor)
    {
        _motor = motor;
    }

    /// <summary>Resuelve inequívocamente gabinete, documento y vínculo de inventario antes de cualquier mutación.</summary>
    /// <param name="nombreGabineteAutorizado">Nombre canónico acreditado en el contexto, nunca autorización por coincidencia de texto.</param>
    /// <param name="idDocumento">ID positivo del registro de gabinete.</param>
    /// <param name="radicadoAutorizado">Radicado canónico de la tarea/contexto autorizado.</param>
    /// <param name="conexion">Conexión abierta al alias documental del servidor.</param>
    /// <param name="transaccion">Transacción activa recibida; no se confirma dentro del lector.</param>
    /// <param name="cancelacion">Cancelación de la operación.</param>
    /// <returns>Dos registros existentes y válidos, con metadatos que permiten comprobar los límites al escribir.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">No puede acreditarse la identidad, estructura o existencia requerida.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    public async Task<DocumentoInventarioTipologia> ResolverDocumentoInventarioAsync(string nombreGabineteAutorizado,
        long idDocumento, string radicadoAutorizado, IDbConnection conexion, IDbTransaction transaccion,
        CancellationToken cancelacion)
    {
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(nombreGabineteAutorizado) || idDocumento <= 0
                || string.IsNullOrWhiteSpace(radicadoAutorizado) || conexion is null || transaccion is null
                || !Regex.IsMatch(nombreGabineteAutorizado, @"\A[A-Za-z_][A-Za-z0-9_]{0,63}\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
                throw CrearRechazoDocumento("TIPDOC-UPD-CONFIGURATION-INVALID");
            var gabinetes = await ConsultarFilasDocumentoAsync<GabineteRegistradoTipologiaRow>(new QueryOptions
            {
                TableName = "system1", RawSelect = "id_gabinete AS Id, NOMBRE AS Nombre",
                Filters = new() { ["NOMBRE"] = nombreGabineteAutorizado }, Limit = 2
            }, conexion, transaccion, true, cancelacion).ConfigureAwait(false);
            if (gabinetes.Count != 1 || gabinetes[0].Id <= 0
                || !string.Equals(gabinetes[0].Nombre, nombreGabineteAutorizado, StringComparison.OrdinalIgnoreCase))
                throw CrearRechazoDocumento("TIPDOC-UPD-CONFIGURATION-INVALID");
            var tablas = await ConsultarFilasDocumentoAsync<MotorTablaTipologiaRow>(new QueryOptions
            {
                TableName = "information_schema.TABLES", RawSelect = "ENGINE AS Motor",
                Filters = new() { ["TABLE_NAME"] = nombreGabineteAutorizado },
                RawConditions = ["AND TABLE_SCHEMA = DATABASE()"], Limit = 2
            }, conexion, transaccion, false, cancelacion).ConfigureAwait(false);
            if (tablas.Count != 1 || !string.Equals(tablas[0].Motor, "InnoDB", StringComparison.OrdinalIgnoreCase))
                throw CrearRechazoDocumento("TIPDOC-UPD-CONFIGURATION-INVALID");
            var columnas = await ConsultarFilasDocumentoAsync<ColumnaGabineteTipologiaRow>(new QueryOptions
            {
                TableName = "information_schema.COLUMNS",
                RawSelect = "COLUMN_NAME AS Nombre, DATA_TYPE AS Tipo, IS_NULLABLE AS AdmiteNull, CHARACTER_MAXIMUM_LENGTH AS LongitudMaxima",
                Filters = new() { ["TABLE_NAME"] = nombreGabineteAutorizado }, RawConditions = ["AND TABLE_SCHEMA = DATABASE()"]
            }, conexion, transaccion, false, cancelacion).ConfigureAwait(false);
            var columnasVerificadas = ValidarColumnasGabinete(columnas);
            var seleccionNombreArea = columnasVerificadas.ContainsKey("NOMBREAREA") ? "NOMBREAREA" : "NULL";
            var documentos = await ConsultarFilasDocumentoAsync<DocumentoGabineteTipologiaRow>(new QueryOptions
            {
                TableName = nombreGabineteAutorizado,
                RawSelect = "ID AS IdDocumento, ENLASE AS Radicado, ID_AREA AS IdArea, " + seleccionNombreArea + " AS NombreArea, ID_SERIE AS IdSerie, NOMBRESERIE AS NombreSerie, ID_SUB_SERIE AS IdSubSerie, NOMBRESUBSERIE AS NombreSubSerie, ID_TIPODOCUMENTO AS IdTipologiaDocumental, TIPODOCUMENTO AS DescripcionTipologia, ESTADO_FIRMA_DIGITAL AS EstadoFirmaDigital",
                Filters = new() { ["ID"] = idDocumento, ["ENLASE"] = radicadoAutorizado }, Limit = 2
            }, conexion, transaccion, true, cancelacion).ConfigureAwait(false);
            if (documentos.Count == 0) throw CrearRechazoDocumento("TIPDOC-UPD-DOCUMENT-NOT-FOUND");
            if (documentos.Count != 1) throw CrearRechazoDocumento("TIPDOC-UPD-CONTEXT-AMBIGUOUS");
            if (documentos[0].IdDocumento != idDocumento
                || !string.Equals(documentos[0].Radicado?.Trim(), radicadoAutorizado.Trim(), StringComparison.OrdinalIgnoreCase))
                throw CrearRechazoDocumento("TIPDOC-UPD-RELATION-INCONSISTENT");
            var inventarios = await ConsultarFilasDocumentoAsync<InventarioDocumentoTipologiaRow>(new QueryOptions
            {
                TableName = "registro_producion_documental",
                RawSelect = "ID_REGISTRO_PRODUCION_DOCUMENTAL AS IdRegistroProduccionDocumental, ID_DOCUMENTO_DOCUARCHI_ALMACEN AS IdDocumento, NOMBRE_GABINETE AS NombreGabinete, ID_AREA_DEPARTAMENTO AS IdArea, NOMBRE_AREA_DEPARTAMENTO AS NombreArea, ID_SERIE_DOCUMENTO AS IdSerie, SERIE_DOCUMENTO AS NombreSerie, ID_SUBSERIE_DOCUMENTO AS IdSubSerie, SUBSERIE_DOCUMENTO AS NombreSubSerie, ID_TIPO_DOCUMENTO AS IdTipologiaDocumental, DESCRIPCION_TIPO_DOCUMENTO AS DescripcionTipologia, EXPEDIENTE_ARCHIVO_ID_EXPEDIENTE AS IdExpedienteDirecto, ESTADO_FIRMA_DIGITAL AS EstadoFirmaDigital, ESTADO_ELIMINA_PRODUCION_DOCUMENTAL AS EstadoEliminaProduccion, ESTADO_ELIMINA_ERROR_ALMACENAMIENTO AS EstadoErrorAlmacenamiento",
                Filters = new() { ["ID_DOCUMENTO_DOCUARCHI_ALMACEN"] = idDocumento, ["NOMBRE_GABINETE"] = nombreGabineteAutorizado }, Limit = 2
            }, conexion, transaccion, true, cancelacion).ConfigureAwait(false);
            if (inventarios.Count != 1) throw CrearRechazoDocumento("TIPDOC-UPD-INVENTORY-INVALID");
            var inventario = inventarios[0];
            if (inventario.IdRegistroProduccionDocumental <= 0 || inventario.IdDocumento != idDocumento
                || !string.Equals(inventario.NombreGabinete, nombreGabineteAutorizado, StringComparison.OrdinalIgnoreCase)
                || inventario.EstadoEliminaProduccion is not 0 || inventario.EstadoErrorAlmacenamiento is not 0)
                throw CrearRechazoDocumento("TIPDOC-UPD-INVENTORY-INVALID");
            if (inventario.IdExpedienteDirecto < 0) throw CrearRechazoDocumento("TIPDOC-UPD-RELATION-INCONSISTENT");
            return new()
            {
                NombreGabinete = nombreGabineteAutorizado, IdGabinete = gabinetes[0].Id,
                Documento = documentos[0], Inventario = inventario, Columnas = columnasVerificadas
            };
        }
        catch (OperationCanceledException) { throw; }
        catch (FalloActualizacionTipologiaException) { throw; }
        catch (Exception causa)
        {
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "lookup", Operacion, causa,
                codigoTecnico: causa is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        }
    }

    /// <summary>Exige columnas de identidad/clasificación/firma; valida NOMBREAREA solo cuando existe, sin crearla ni inferir su valor.</summary>
    /// <param name="columnas">Metadatos físicos del gabinete registrado.</param>
    /// <returns>Índice sin distinguir mayúsculas que conserva nullable y longitud para la escritura posterior.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Falta una columna, tiene tipo incompatible o se repite.</exception>
    private static IReadOnlyDictionary<string, ColumnaGabineteTipologiaRow> ValidarColumnasGabinete(IReadOnlyList<ColumnaGabineteTipologiaRow> columnas)
    {
        var resultado = new Dictionary<string, ColumnaGabineteTipologiaRow>(StringComparer.OrdinalIgnoreCase);
        foreach (var columna in columnas)
        {
            if (string.IsNullOrWhiteSpace(columna.Nombre) || !resultado.TryAdd(columna.Nombre, columna))
                throw CrearRechazoDocumento("TIPDOC-UPD-CONFIGURATION-INVALID");
        }
        foreach (var nombre in ColumnasNumericas.Concat(ColumnasTexto).Concat(resultado.ContainsKey("NOMBREAREA") ? new[] { "NOMBREAREA" } : Array.Empty<string>()))
        {
            if (!resultado.TryGetValue(nombre, out var columna)) throw CrearRechazoDocumento("TIPDOC-UPD-CONFIGURATION-INVALID");
            var tipo = columna.Tipo?.ToLowerInvariant();
            if (ColumnasNumericas.Contains(nombre)
                ? tipo is not ("tinyint" or "smallint" or "mediumint" or "int" or "integer" or "bigint")
                : tipo is not ("char" or "varchar" or "tinytext" or "text" or "mediumtext" or "longtext"))
                throw CrearRechazoDocumento("TIPDOC-UPD-CONFIGURATION-INVALID");
        }
        return resultado;
    }

    /// <summary>Ejecuta una lectura sin abrir conexiones adicionales y conserva la causa de resultados fallidos.</summary>
    /// <typeparam name="TFila">Proyección de metadatos o valores existentes.</typeparam>
    /// <param name="consulta">Consulta fija o de gabinete validado con valores parametrizados.</param>
    /// <param name="conexion">Conexión abierta del caso de uso.</param>
    /// <param name="transaccion">Transacción recibida.</param>
    /// <param name="bloquear">Solicita FOR UPDATE solo para tablas de negocio, no information_schema.</param>
    /// <param name="cancelacion">Cancelación antes y después de la lectura.</param>
    /// <returns>Filas reales, incluidas las necesarias para detectar multiplicidad.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Fallo de lectura con diagnóstico interno preservado.</exception>
    private async Task<IReadOnlyList<TFila>> ConsultarFilasDocumentoAsync<TFila>(QueryOptions consulta,
        IDbConnection conexion, IDbTransaction transaccion, bool bloquear, CancellationToken cancelacion) where TFila : class
    {
        cancelacion.ThrowIfCancellationRequested();
        consulta.LockMode = bloquear ? QueryLockMode.ForUpdate : QueryLockMode.None;
        var resultado = await _motor.GetAllBeginTransAsync<TFila>(consulta, conexion, transaccion, bloquear).ConfigureAwait(false);
        cancelacion.ThrowIfCancellationRequested();
        if (!resultado.Success || resultado.Data is null)
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "lookup", Operacion,
                resultado.Cause, resultado.ErrorMessage,
                resultado.Cause is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        return resultado.Data?.ToArray() ?? [];
    }

    /// <summary>Identifica un rechazo sin incluir nombres de gabinete, radicado ni valores SQL en el mensaje público.</summary>
    /// <param name="codigo">Código funcional controlado del lector.</param>
    /// <returns>Fallo con etapa y operación acreditadas, sin inventar una causa técnica.</returns>
    private static FalloActualizacionTipologiaException CrearRechazoDocumento(string codigo)
        => new(codigo, "lookup", Operacion);

}
