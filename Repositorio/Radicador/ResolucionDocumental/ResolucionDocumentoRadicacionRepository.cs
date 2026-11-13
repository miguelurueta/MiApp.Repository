using System.Data;
using System.Data.Common;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Extensions.Configuration;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Models.Models.Radicacion.ResolucionDocumental;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.ResolucionDocumental;

/// <summary>Consulta configuración e identidad documental sin ejecutar escrituras ni depender del repositorio del alta.</summary>
public interface IResolucionDocumentoRadicacionRepository
{
    /// <summary>Acredita alias y ubicación de una conexión aportada sin abrir conexiones ni ejecutar SQL.</summary>
    /// <param name="aliasDa">Alias del contexto autenticado.</param>
    /// <param name="conexion">Conexión abierta que debe pertenecer a ese contexto.</param>
    /// <returns>Verdadero si servidor/base y alias concuerdan; fallos técnicos de configuración se propagan al orquestador.</returns>
    bool ValidarConexionContextoDocumental(string aliasDa, IDbConnection conexion);

    /// <summary>Resuelve y valida la tabla de una plantilla explícita, incluyendo plantillas históricas inactivas.</summary>
    /// <param name="idPlantilla">ID positivo de configuración backend.</param>
    /// <param name="aliasDa">Alias autenticado al que pertenecen datos y recursos aportados.</param>
    /// <param name="diagnostico">Captura interna de causa principal y limpieza secundaria.</param>
    /// <param name="conexion">Conexión abierta del llamador; nula para crear una propia.</param>
    /// <param name="transaccion">Transacción de esa conexión; no se confirma ni libera.</param>
    /// <param name="bloquear">Solicita bloqueo de revalidación y exige transacción.</param>
    /// <param name="cancellationToken">Cancelación de etapas nuevas; la lectura del motor transaccional conserva su límite sin token.</param>
    /// <returns>Tabla contrastada o motivo interno controlado, sin información del proveedor.</returns>
    Task<ResultadoResolucionDocumental<PlantillaDocumentalRadicacion>> ConsultarTablaPlantillaRadicacionAsync(
        int idPlantilla, string aliasDa, DatabaseOperationDiagnostics diagnostico, IDbConnection? conexion = null,
        IDbTransaction? transaccion = null, bool bloquear = false, CancellationToken cancellationToken = default);

    /// <summary>Contrasta índice, configuración y fila real del consecutivo completo sin sustituir identidades.</summary>
    /// <param name="consecutivo">Consecutivo completo, no un fragmento de búsqueda.</param>
    /// <param name="aliasDa">Alias autenticado correspondiente a los recursos aportados.</param>
    /// <param name="diagnostico">Causa interna disponible y fallos secundarios.</param>
    /// <param name="idPlantilla">Identidad explícita opcional que debe coincidir con la persistida.</param>
    /// <param name="idDocumento">ID documental explícito opcional que debe coincidir.</param>
    /// <param name="conexion">Conexión del llamador o nula para una lectura propia.</param>
    /// <param name="transaccion">Transacción del llamador, si existe.</param>
    /// <param name="bloquear">Revalida con bloqueo únicamente dentro de transacción.</param>
    /// <param name="cancellationToken">Cancelación entre etapas y consultas Dapper cancelables.</param>
    /// <returns>Identidad completa o motivo diferenciado de ausencia, contradicción y fallo técnico.</returns>
    Task<ResultadoResolucionDocumental<IdentidadDocumentalRadicacion>> ConsultarIdentidadDocumentoRadicacionAsync(
        string consecutivo, string aliasDa, DatabaseOperationDiagnostics diagnostico, int? idPlantilla = null,
        long? idDocumento = null, IDbConnection? conexion = null, IDbTransaction? transaccion = null,
        bool bloquear = false, CancellationToken cancellationToken = default);
}

/// <summary>Lee únicamente metadata e identidad con valores parametrizados e identificadores de configuración validada.</summary>
public sealed class ResolucionDocumentoRadicacionRepository : IResolucionDocumentoRadicacionRepository
{
    private readonly IDbConnectionFactory _fabrica;
    private readonly IDapperCrudEngine _motor;
    private readonly IConfiguration _configuracion;
    private static readonly Regex IdentificadorSql = new("^[A-Za-z_][A-Za-z0-9_]{0,99}$", RegexOptions.CultureInvariant);

    /// <summary>Reutiliza la fábrica y el motor existentes para respetar contexto y recursos transaccionales.</summary>
    /// <param name="fabrica">Fábrica de conexiones por alias autenticado y proveedor existente.</param>
    /// <param name="motor">Motor usado para configuración dentro de una transacción aportada.</param>
    /// <param name="configuracion">Configuración de la fábrica para contrastar alias y recursos aportados sin abrir conexiones adicionales.</param>
    public ResolucionDocumentoRadicacionRepository(IDbConnectionFactory fabrica, IDapperCrudEngine motor, IConfiguration configuracion)
    {
        _fabrica = fabrica;
        _motor = motor;
        _configuracion = configuracion;
    }

    /// <summary>Acredita alias y ubicación de una conexión aportada sin abrir conexiones ni ejecutar SQL.</summary>
    /// <param name="aliasDa">Alias del contexto autenticado.</param>
    /// <param name="conexion">Conexión abierta que debe pertenecer a ese contexto.</param>
    /// <returns>Verdadero si servidor/base y alias concuerdan; fallos técnicos de configuración se propagan al orquestador.</returns>
    public bool ValidarConexionContextoDocumental(string aliasDa, IDbConnection conexion)
    {
        if (string.IsNullOrWhiteSpace(aliasDa) || conexion.State != ConnectionState.Open ||
            !_fabrica.GetAvailableAliases().Contains(aliasDa, StringComparer.OrdinalIgnoreCase)) return false;
        var proveedor = _fabrica.ProviderBsd().ToLowerInvariant();
        return proveedor is "mysql" or "mariadb" or "postgresql" or "sqlserver"
            && CorrespondeConexionAlAliasDocumental(conexion, aliasDa, proveedor);
    }

    /// <summary>Resuelve y valida la tabla de una plantilla explícita, incluyendo plantillas históricas inactivas.</summary>
    /// <param name="idPlantilla">ID positivo de configuración backend.</param>
    /// <param name="aliasDa">Alias autenticado al que pertenecen datos y recursos aportados.</param>
    /// <param name="diagnostico">Captura interna de causa principal y limpieza secundaria.</param>
    /// <param name="conexion">Conexión abierta del llamador; nula para crear una propia.</param>
    /// <param name="transaccion">Transacción de esa conexión; no se confirma ni libera.</param>
    /// <param name="bloquear">Solicita bloqueo de revalidación y exige transacción.</param>
    /// <param name="cancellationToken">Cancelación de etapas nuevas; la lectura del motor transaccional conserva su límite sin token.</param>
    /// <returns>Tabla contrastada o motivo interno controlado, sin información del proveedor.</returns>
    public Task<ResultadoResolucionDocumental<PlantillaDocumentalRadicacion>> ConsultarTablaPlantillaRadicacionAsync(
        int idPlantilla, string aliasDa, DatabaseOperationDiagnostics diagnostico, IDbConnection? conexion = null,
        IDbTransaction? transaccion = null, bool bloquear = false, CancellationToken cancellationToken = default)
        => cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<ResultadoResolucionDocumental<PlantillaDocumentalRadicacion>>(cancellationToken)
            : idPlantilla <= 0 ? Task.FromResult(new ResultadoResolucionDocumental<PlantillaDocumentalRadicacion> { Motivo = MotivoResolucionDocumental.EntradaInvalida })
            : EjecutarLecturaDocumentalAsync(aliasDa, diagnostico, conexion, transaccion, bloquear, cancellationToken,
            async (actual, proveedor) =>
            {
                if (idPlantilla <= 0) throw new RechazoResolucionDocumental(MotivoResolucionDocumental.EntradaInvalida);
                var plantilla = await ConsultarConfiguracionValidadaAsync(idPlantilla, aliasDa, actual, transaccion, bloquear, proveedor, diagnostico, cancellationToken);
                return plantilla;
            });

    /// <summary>Contrasta índice, configuración y fila real del consecutivo completo sin sustituir identidades.</summary>
    /// <param name="consecutivo">Consecutivo completo, no un fragmento de búsqueda.</param>
    /// <param name="aliasDa">Alias autenticado correspondiente a los recursos aportados.</param>
    /// <param name="diagnostico">Causa interna disponible y fallos secundarios.</param>
    /// <param name="idPlantilla">Identidad explícita opcional que debe coincidir con la persistida.</param>
    /// <param name="idDocumento">ID documental explícito opcional que debe coincidir.</param>
    /// <param name="conexion">Conexión del llamador o nula para una lectura propia.</param>
    /// <param name="transaccion">Transacción del llamador, si existe.</param>
    /// <param name="bloquear">Revalida con bloqueo únicamente dentro de transacción.</param>
    /// <param name="cancellationToken">Cancelación entre etapas y consultas Dapper cancelables.</param>
    /// <returns>Identidad completa o motivo diferenciado de ausencia, contradicción y fallo técnico.</returns>
    public Task<ResultadoResolucionDocumental<IdentidadDocumentalRadicacion>> ConsultarIdentidadDocumentoRadicacionAsync(
        string consecutivo, string aliasDa, DatabaseOperationDiagnostics diagnostico, int? idPlantilla = null,
        long? idDocumento = null, IDbConnection? conexion = null, IDbTransaction? transaccion = null,
        bool bloquear = false, CancellationToken cancellationToken = default)
        => cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<ResultadoResolucionDocumental<IdentidadDocumentalRadicacion>>(cancellationToken)
            : string.IsNullOrWhiteSpace(consecutivo) || consecutivo.Length > 120 || idPlantilla is <= 0 || idDocumento is <= 0
                ? Task.FromResult(new ResultadoResolucionDocumental<IdentidadDocumentalRadicacion> { Motivo = MotivoResolucionDocumental.EntradaInvalida })
                : EjecutarLecturaDocumentalAsync(aliasDa, diagnostico, conexion, transaccion, bloquear, cancellationToken,
            async (actual, proveedor) =>
            {
                if (string.IsNullOrWhiteSpace(consecutivo) || consecutivo.Length > 120 || idPlantilla is <= 0 || idDocumento is <= 0)
                    throw new RechazoResolucionDocumental(MotivoResolucionDocumental.EntradaInvalida);
                var columnas = await ConsultarColumnasDocumentalesAsync(actual, transaccion, "ra_registro_general_radicacion", proveedor, cancellationToken);
                var columnaPlantilla = ResolverColumnaDocumental(columnas, "System_Plantilla_Radicado_id_Plantilla", "id_plantilla");
                var columnaDocumento = ResolverColumnaDocumental(columnas, "id_Radicado_plantilla", "id_radicado");
                var columnaTabla = ResolverColumnaDocumental(columnas, "Nombre_plantilla_radicado", "nombre_plantilla");
                var columnaConsecutivo = ResolverColumnaDocumental(columnas, "Consecutivo_Rad", "consecutivo");
                var seleccion = $"{DelimitarIdentificadorDocumental(columnaPlantilla, proveedor)} AS Plantilla, {DelimitarIdentificadorDocumental(columnaDocumento, proveedor)} AS Documento, {DelimitarIdentificadorDocumental(columnaTabla, proveedor)} AS Tabla, {DelimitarIdentificadorDocumental(columnaConsecutivo, proveedor)} AS Consecutivo";
                var sql = ConstruirConsultaDocumental("ra_registro_general_radicacion", seleccion,
                    $"{DelimitarIdentificadorDocumental(columnaConsecutivo, proveedor)} = @consecutivo", proveedor, bloquear);
                var referencias = (await actual.QueryAsync<ReferenciaGeneralDocumental>(new CommandDefinition(sql,
                    new { consecutivo }, transaccion, cancellationToken: cancellationToken))).AsList();
                if (referencias.Count == 0) throw new RechazoResolucionDocumental(MotivoResolucionDocumental.ReferenciaNoEncontrada);
                if (referencias.Count != 1) throw new RechazoResolucionDocumental(MotivoResolucionDocumental.ReferenciaAmbigua);
                var referencia = referencias[0];
                if (referencia.Plantilla <= 0 || referencia.Documento <= 0 ||
                    idPlantilla.HasValue && idPlantilla != referencia.Plantilla || idDocumento.HasValue && idDocumento != referencia.Documento ||
                    !string.Equals(referencia.Consecutivo, consecutivo, StringComparison.Ordinal))
                    throw new RechazoResolucionDocumental(MotivoResolucionDocumental.IdentidadInconsistente);
                PlantillaDocumentalRadicacion plantilla;
                try
                {
                    plantilla = await ConsultarConfiguracionValidadaAsync(referencia.Plantilla, aliasDa, actual, transaccion,
                        bloquear, proveedor, diagnostico, cancellationToken);
                }
                catch (RechazoResolucionDocumental rechazo) when (rechazo.Motivo == MotivoResolucionDocumental.PlantillaNoEncontrada)
                {
                    throw new RechazoResolucionDocumental(MotivoResolucionDocumental.ReferenciaHuerfana);
                }
                if (!string.Equals(referencia.Tabla, plantilla.Tabla, StringComparison.Ordinal))
                    throw new RechazoResolucionDocumental(MotivoResolucionDocumental.IdentidadInconsistente);
                cancellationToken.ThrowIfCancellationRequested();
                var sqlDocumento = ConstruirConsultaDocumental(plantilla.Tabla,
                    $"{DelimitarIdentificadorDocumental("id_Radicado", proveedor)} AS Documento, {DelimitarIdentificadorDocumental("System_Plantilla_Radicado_id_Plantilla", proveedor)} AS Plantilla, {DelimitarIdentificadorDocumental("Consecutivo_Rad", proveedor)} AS Consecutivo",
                    $"{DelimitarIdentificadorDocumental("id_Radicado", proveedor)} = @Documento AND {DelimitarIdentificadorDocumental("System_Plantilla_Radicado_id_Plantilla", proveedor)} = @Plantilla", proveedor, bloquear);
                var documentos = (await actual.QueryAsync<ReferenciaGeneralDocumental>(new CommandDefinition(sqlDocumento,
                    referencia, transaccion, cancellationToken: cancellationToken))).AsList();
                if (documentos.Count == 0) throw new RechazoResolucionDocumental(MotivoResolucionDocumental.ReferenciaHuerfana);
                if (documentos.Count != 1) throw new RechazoResolucionDocumental(MotivoResolucionDocumental.ReferenciaAmbigua);
                var documento = documentos[0];
                if (documento.Documento != referencia.Documento || documento.Plantilla != referencia.Plantilla ||
                    !string.Equals(documento.Consecutivo, consecutivo, StringComparison.Ordinal))
                    throw new RechazoResolucionDocumental(MotivoResolucionDocumental.IdentidadInconsistente);
                return new IdentidadDocumentalRadicacion { IdPlantilla = referencia.Plantilla, IdDocumento = referencia.Documento,
                    Consecutivo = documento.Consecutivo, Tabla = plantilla.Tabla, Direccion = plantilla.Direccion };
            });

    /// <summary>Gestiona solamente conexiones propias y convierte rechazos/fallos sin perder causas secundarias.</summary>
    /// <typeparam name="T">Dato interno resuelto por la lectura.</typeparam>
    /// <param name="aliasDa">Alias autenticado correspondiente a los recursos del llamador.</param>
    /// <param name="diagnostico">Causa interna compartida durante la operación.</param>
    /// <param name="conexion">Recurso ajeno opcional; nunca se libera aquí.</param>
    /// <param name="transaccion">Transacción ajena cuya pertenencia se valida.</param>
    /// <param name="bloquear">Bloqueo solicitado, válido solo con transacción.</param>
    /// <param name="cancellationToken">Cancelación observable antes de adquirir recursos y entre consultas.</param>
    /// <param name="lectura">Lectura interna que no ejecuta escrituras.</param>
    /// <returns>Resultado tipado o motivo controlado; cancelación se propaga.</returns>
    private async Task<ResultadoResolucionDocumental<T>> EjecutarLecturaDocumentalAsync<T>(string aliasDa,
        DatabaseOperationDiagnostics diagnostico, IDbConnection? conexion, IDbTransaction? transaccion, bool bloquear,
        CancellationToken cancellationToken, Func<IDbConnection, string, Task<T>> lectura) where T : class
    {
        ArgumentNullException.ThrowIfNull(diagnostico);
        IDbConnection? propia = null;
        var resultado = new ResultadoResolucionDocumental<T> { Motivo = MotivoResolucionDocumental.FalloConsulta };
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(aliasDa) || !_fabrica.GetAvailableAliases().Contains(aliasDa, StringComparer.OrdinalIgnoreCase) ||
                conexion is not null && conexion.State != ConnectionState.Open ||
                transaccion is not null && (conexion is null || !ReferenceEquals(transaccion.Connection, conexion)) || bloquear && transaccion is null)
                throw new RechazoResolucionDocumental(MotivoResolucionDocumental.ContextoInvalido);
            var proveedor = _fabrica.ProviderBsd().ToLowerInvariant();
            if (proveedor is not ("mysql" or "mariadb" or "postgresql" or "sqlserver"))
                throw new RechazoResolucionDocumental(MotivoResolucionDocumental.EsquemaIncompatible);
            if (conexion is not null && !ValidarConexionContextoDocumental(aliasDa, conexion))
                throw new RechazoResolucionDocumental(MotivoResolucionDocumental.ContextoInvalido);
            var actual = conexion ?? (propia = await _fabrica.GetOpenConnectionAsync(aliasDa));
            cancellationToken.ThrowIfCancellationRequested();
            resultado = new() { Valor = await lectura(actual, proveedor), Motivo = MotivoResolucionDocumental.Ninguno };
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) { throw; }
        catch (RechazoResolucionDocumental rechazo) { resultado = new() { Motivo = rechazo.Motivo }; }
        catch (Exception causa)
        {
            diagnostico.Capture("read-document-resolution", causa);
            resultado = new() { Motivo = MotivoResolucionDocumental.FalloConsulta };
        }
        finally
        {
            try { propia?.Dispose(); }
            catch (Exception secundaria)
            {
                if (!resultado.EsCorrecto && !diagnostico.Failed) diagnostico.Capture("read-document-resolution", null);
                diagnostico.CaptureSecondary("dispose-document-resolution", secundaria);
                if (resultado.EsCorrecto) resultado = new() { Motivo = MotivoResolucionDocumental.FalloConsulta };
            }
        }
        return resultado;
    }

    /// <summary>Contrasta servidor/base configurados con el recurso recibido, sin leer ni registrar credenciales.</summary>
    /// <param name="conexion">Conexión abierta que el llamador conserva.</param>
    /// <param name="aliasDa">Alias autenticado que debe corresponder a esa conexión.</param>
    /// <param name="proveedor">Proveedor reconocido por la fábrica existente.</param>
    /// <returns>Verdadero únicamente cuando la configuración acredita servidor/base coincidentes.</returns>
    private bool CorrespondeConexionAlAliasDocumental(IDbConnection conexion, string aliasDa, string proveedor)
    {
        var prefijo = proveedor switch { "mysql" or "mariadb" => "MySqlConnection_", "postgresql" => "PostgresConnection_", _ => "SqlServerConnection_" };
        var cadena = _configuracion.GetSection("ConnectionStrings").GetChildren()
            .FirstOrDefault(item => item.Key.Equals(prefijo + aliasDa, StringComparison.OrdinalIgnoreCase))?.Value;
        if (string.IsNullOrWhiteSpace(cadena)) return false;
        var esperada = new DbConnectionStringBuilder { ConnectionString = cadena };
        var actual = new DbConnectionStringBuilder { ConnectionString = conexion.ConnectionString };
        var baseEsperada = ObtenerDatoConexionDocumental(esperada, "Database", "Initial Catalog");
        var servidorEsperado = ObtenerDatoConexionDocumental(esperada, "Server", "Host", "Data Source");
        var puertoPredeterminado = proveedor is "mysql" or "mariadb" ? "3306" : proveedor == "postgresql" ? "5432" : "1433";
        var puertoEsperado = ObtenerDatoConexionDocumental(esperada, "Port");
        var puertoActual = ObtenerDatoConexionDocumental(actual, "Port");
        return !string.IsNullOrWhiteSpace(baseEsperada) && !string.IsNullOrWhiteSpace(servidorEsperado)
            && string.Equals(baseEsperada, conexion.Database, StringComparison.Ordinal)
            && string.Equals(baseEsperada, ObtenerDatoConexionDocumental(actual, "Database", "Initial Catalog"), StringComparison.Ordinal)
            && string.Equals(servidorEsperado, ObtenerDatoConexionDocumental(actual, "Server", "Host", "Data Source"), StringComparison.OrdinalIgnoreCase)
            && string.Equals(puertoEsperado.Length == 0 ? puertoPredeterminado : puertoEsperado,
                puertoActual.Length == 0 ? puertoPredeterminado : puertoActual, StringComparison.Ordinal);
    }

    /// <summary>Obtiene únicamente un dato de ubicación permitido dentro de una cadena mantenida en memoria.</summary>
    /// <param name="opciones">Opciones de conexión que no se registran ni devuelven al consumidor.</param>
    /// <param name="nombres">Claves constantes de servidor/base que pueden consultarse.</param>
    /// <returns>Valor de ubicación o vacío cuando no se puede acreditar; no lee claves de credenciales.</returns>
    private static string ObtenerDatoConexionDocumental(DbConnectionStringBuilder opciones, params string[] nombres)
        => nombres.Select(nombre => opciones.TryGetValue(nombre, out var valor) ? Convert.ToString(valor) : null)
            .FirstOrDefault(valor => !string.IsNullOrWhiteSpace(valor)) ?? "";

    /// <summary>Lee configuración por ID en la misma conexión, valida tabla/esquema y mantiene inactivas históricas.</summary>
    /// <param name="idPlantilla">ID explícito que nunca se sustituye por default.</param>
    /// <param name="aliasDa">Contexto backend autenticado.</param>
    /// <param name="conexion">Conexión vigente de la operación.</param>
    /// <param name="transaccion">Transacción vigente opcional.</param>
    /// <param name="bloquear">Solicitud de revalidación bloqueante.</param>
    /// <param name="proveedor">Proveedor reconocido por la fábrica existente.</param>
    /// <param name="diagnostico">Captura de fallo del motor, también sin excepción.</param>
    /// <param name="cancellationToken">Cancelación Dapper o comprobación alrededor del motor sin token.</param>
    /// <returns>Configuración validada; propaga rechazo controlado o fallo técnico al envoltorio.</returns>
    private async Task<PlantillaDocumentalRadicacion> ConsultarConfiguracionValidadaAsync(int idPlantilla, string aliasDa,
        IDbConnection conexion, IDbTransaction? transaccion, bool bloquear, string proveedor,
        DatabaseOperationDiagnostics diagnostico, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var columnas = await ConsultarColumnasDocumentalesAsync(conexion, transaccion, "system_plantilla_radicado", proveedor, cancellationToken);
        foreach (var columna in new[] { "id_Plantilla", "Nombre_Plantilla_Radicado", "Tipo_Plantilla", "Estado_Plantilla" })
            ResolverColumnaDocumental(columnas, columna);
        List<SystemPlantillaRadicado> configuraciones;
        if (transaccion is not null)
        {
            var opciones = new QueryOptions { TableName = "system_plantilla_radicado", DefaultAlias = aliasDa, Limit = 2,
                RawSelect = "id_Plantilla, Nombre_Plantilla_Radicado, Tipo_Plantilla, Estado_Plantilla",
                Filters = new() { ["id_Plantilla"] = idPlantilla }, LockMode = bloquear ? QueryLockMode.ForUpdate : QueryLockMode.None };
            var consulta = await _motor.GetAllBeginTransAsync<SystemPlantillaRadicado>(opciones, conexion, transaccion, bloquear);
            cancellationToken.ThrowIfCancellationRequested();
            if (consulta is null || !consulta.Success)
            {
                diagnostico.Capture("read-document-template", consulta?.Cause);
                throw new RechazoResolucionDocumental(MotivoResolucionDocumental.FalloConsulta);
            }
            configuraciones = consulta.Data?.ToList() ?? [];
        }
        else
        {
            // GetAllAsync no permite reutilizar esta conexión ni recibe CancellationToken.
            // Dapper conserva ambos; no se abre otra conexión para completar la identidad.
            var sql = ConstruirConsultaDocumental("system_plantilla_radicado",
                string.Join(", ", new[] { "id_Plantilla", "Nombre_Plantilla_Radicado", "Tipo_Plantilla", "Estado_Plantilla" }.Select(columna => DelimitarIdentificadorDocumental(columna, proveedor))),
                DelimitarIdentificadorDocumental("id_Plantilla", proveedor) + " = @idPlantilla", proveedor, false);
            configuraciones = (await conexion.QueryAsync<SystemPlantillaRadicado>(new CommandDefinition(sql,
                new { idPlantilla }, cancellationToken: cancellationToken))).AsList();
        }
        if (configuraciones.Count == 0) throw new RechazoResolucionDocumental(MotivoResolucionDocumental.PlantillaNoEncontrada);
        if (configuraciones.Count != 1) throw new RechazoResolucionDocumental(MotivoResolucionDocumental.ReferenciaAmbigua);
        var fila = configuraciones[0];
        if (fila.id_Plantilla != idPlantilla) throw new RechazoResolucionDocumental(MotivoResolucionDocumental.IdentidadInconsistente);
        if (!IdentificadorSql.IsMatch(fila.Nombre_Plantilla_Radicado ?? "")) throw new RechazoResolucionDocumental(MotivoResolucionDocumental.TablaNoPermitida);
        var direccion = fila.Tipo_Plantilla?.Trim().ToUpperInvariant() switch
        {
            "RADICACION ENTRANTE" => DireccionPlantillaRadicacion.Entrante,
            "RADICACION SALIENTE" => DireccionPlantillaRadicacion.Saliente,
            _ => throw new RechazoResolucionDocumental(MotivoResolucionDocumental.EsquemaIncompatible)
        };
        var columnasDocumento = await ConsultarColumnasDocumentalesAsync(conexion, transaccion, fila.Nombre_Plantilla_Radicado!, proveedor, cancellationToken);
        foreach (var columna in new[] { "id_Radicado", "System_Plantilla_Radicado_id_Plantilla", "Consecutivo_Rad" })
            ResolverColumnaDocumental(columnasDocumento, columna);
        return new() { IdPlantilla = fila.id_Plantilla, Tabla = fila.Nombre_Plantilla_Radicado!, Direccion = direccion, Activa = fila.Estado_Plantilla == 1 };
    }

    /// <summary>Consulta metadata del contexto actual con nombre de tabla parametrizado.</summary>
    /// <param name="conexion">Conexión de lectura vigente.</param>
    /// <param name="transaccion">Transacción que permanece propiedad del llamador.</param>
    /// <param name="tabla">Identificador procedente de constantes o configuración backend.</param>
    /// <param name="proveedor">Proveedor reconocido que determina el catálogo actual.</param>
    /// <param name="cancellationToken">Cancelación efectiva de esta consulta nueva.</param>
    /// <returns>Columnas reales del contexto; una tabla ausente se representa con colección vacía.</returns>
    private static async Task<Dictionary<string, string>> ConsultarColumnasDocumentalesAsync(IDbConnection conexion,
        IDbTransaction? transaccion, string tabla, string proveedor, CancellationToken cancellationToken)
    {
        if (!IdentificadorSql.IsMatch(tabla)) throw new RechazoResolucionDocumental(MotivoResolucionDocumental.TablaNoPermitida);
        var condicion = proveedor switch
        {
            "mysql" or "mariadb" => "TABLE_SCHEMA = DATABASE()",
            "postgresql" => "TABLE_CATALOG = current_database() AND TABLE_SCHEMA = current_schema()",
            _ => "TABLE_CATALOG = DB_NAME() AND TABLE_SCHEMA = SCHEMA_NAME()"
        };
        var columnas = await conexion.QueryAsync<string>(new CommandDefinition(
            $"SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE {condicion} AND TABLE_NAME = @tabla",
            new { tabla }, transaccion, cancellationToken: cancellationToken));
        return columnas.Distinct(StringComparer.OrdinalIgnoreCase).ToDictionary(columna => columna, columna => columna, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Resuelve exclusivamente alternativas constantes conocidas, rechazando esquemas incompletos.</summary>
    /// <param name="columnas">Columnas leídas del catálogo actual.</param>
    /// <param name="alternativas">Nombres constantes acreditados por el escritor existente.</param>
    /// <returns>Nombre real de la columna; rechaza si ninguna alternativa existe.</returns>
    private static string ResolverColumnaDocumental(Dictionary<string, string> columnas, params string[] alternativas)
        => alternativas.Select(nombre => columnas.GetValueOrDefault(nombre)).FirstOrDefault(nombre => nombre is not null)
           ?? throw new RechazoResolucionDocumental(MotivoResolucionDocumental.EsquemaIncompatible);

    /// <summary>Delimita un identificador simple validado sin admitir schema, expresiones ni entradas HTTP.</summary>
    /// <param name="nombre">Nombre constante o resuelto desde metadata backend.</param>
    /// <param name="proveedor">Proveedor reconocido para la delimitación.</param>
    /// <returns>Identificador delimitado; rechaza sintaxis ajena al contrato.</returns>
    private static string DelimitarIdentificadorDocumental(string nombre, string proveedor)
    {
        if (!IdentificadorSql.IsMatch(nombre)) throw new RechazoResolucionDocumental(MotivoResolucionDocumental.TablaNoPermitida);
        return proveedor switch { "mysql" or "mariadb" => $"`{nombre}`", "sqlserver" => $"[{nombre}]", _ => $"\"{nombre}\"" };
    }

    /// <summary>Construye una lectura acotada; proyección y condición son expresiones internas controladas.</summary>
    /// <param name="tabla">Tabla constante o configurada previamente validada.</param>
    /// <param name="seleccion">Columnas internas delimitadas, nunca texto HTTP.</param>
    /// <param name="condicion">Predicado interno con valores parametrizados.</param>
    /// <param name="proveedor">Proveedor que determina límite y bloqueo.</param>
    /// <param name="bloquear">Bloqueo solicitado dentro de transacción validada.</param>
    /// <returns>SQL interno de lectura de hasta dos filas; no se publica en diagnóstico.</returns>
    private static string ConstruirConsultaDocumental(string tabla, string seleccion, string condicion, string proveedor, bool bloquear)
    {
        var sqlServer = proveedor == "sqlserver";
        return $"SELECT {(sqlServer ? "TOP (2) " : "")}{seleccion} FROM {DelimitarIdentificadorDocumental(tabla, proveedor)}"
            + (sqlServer && bloquear ? " WITH (UPDLOCK, HOLDLOCK)" : "") + $" WHERE {condicion}"
            + (sqlServer ? "" : " LIMIT 2") + (!sqlServer && bloquear ? " FOR UPDATE" : "");
    }

    private sealed class ReferenciaGeneralDocumental
    {
        public int Plantilla { get; set; }
        public long Documento { get; set; }
        public string Tabla { get; set; } = "";
        public string Consecutivo { get; set; } = "";
    }

    /// <summary>Rechazo interno controlado; su mensaje nunca contiene identificadores ni datos de documento.</summary>
    private sealed class RechazoResolucionDocumental : Exception
    {
        public MotivoResolucionDocumental Motivo { get; }
        /// <summary>Conserva el motivo controlado sin fabricar una causa de proveedor.</summary>
        /// <param name="motivo">Clasificación del rechazo interno.</param>
        public RechazoResolucionDocumental(MotivoResolucionDocumental motivo) : base("Resolución documental rechazada.") => Motivo = motivo;
    }
}
