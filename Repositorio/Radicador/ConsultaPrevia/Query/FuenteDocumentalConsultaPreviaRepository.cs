using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using MiApp.Models.Models.Radicacion.ConsultaPrevia;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Models.Models.Radicacion.ResolucionDocumental;
using MiApp.Repository.Repositorio.DataAccess;
using MiApp.Repository.Repositorio.Radicador.ResolucionDocumental;

namespace MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Query;

/// <summary>Acredita el contexto interno y las columnas de lectura, sin aceptar identificadores físicos HTTP.</summary>
public interface IFuenteDocumentalConsultaPreviaRepository
{
    /// <summary>Reutiliza la configuración acreditada o resuelve por ID para llamadores internos de transición.</summary>
    /// <param name="idPlantilla">Plantilla explícita de la consulta.</param>
    /// <param name="tipo">Dirección normalizada solicitada.</param>
    /// <param name="alias">Alias autenticado de datos.</param>
    /// <param name="plantilla">Configuración resuelta por el servicio, si existe.</param>
    /// <param name="aliasResuelto">Alias bajo el que se obtuvo esa configuración.</param>
    /// <param name="diagnostico">Captura interna de causa principal y secundarios.</param>
    /// <param name="cancellationToken">Cancelación entre etapas de lectura.</param>
    /// <returns>Configuración correspondiente a plantilla, dirección y alias o fallo interno controlado.</returns>
    Task<PlantillaDocumentalRadicacion> AcreditarPlantillaConsultaPreviaAsync(long idPlantilla, string tipo,
        string alias, PlantillaDocumentalRadicacion? plantilla, string? aliasResuelto,
        DatabaseOperationDiagnostics diagnostico, CancellationToken cancellationToken);

    /// <summary>Reutiliza identidad contrastada o la obtiene para el detalle interno sin listado previo.</summary>
    /// <param name="query">Consecutivo, plantilla, dirección e identidad opcional de backend.</param>
    /// <param name="alias">Alias autenticado correspondiente a la lectura.</param>
    /// <param name="diagnostico">Causa y secundarios que no se serializan.</param>
    /// <param name="cancellationToken">Cancelación observable del recorrido.</param>
    /// <returns>Identidad concordante o rechazo controlado, sin sustitución por otra plantilla.</returns>
    Task<IdentidadDocumentalRadicacion> AcreditarIdentidadConsultaPreviaAsync(ConsultaPreviaRadicadoDetalleQuery query,
        string alias, DatabaseOperationDiagnostics diagnostico, CancellationToken cancellationToken);

    /// <summary>Contrasta las columnas de un plan permitido con el esquema del alias actual.</summary>
    /// <param name="tabla">Identificador simple acreditado de tabla.</param>
    /// <param name="columnas">Columnas físicas del plan de servidor con alias r.</param>
    /// <param name="alias">Alias autenticado del esquema consultado.</param>
    /// <param name="diagnostico">Causa técnica y limpieza secundaria internas.</param>
    /// <param name="cancellationToken">Cancelación de metadata y etapas siguientes.</param>
    /// <returns>Tarea completada únicamente si existen todas las columnas requeridas.</returns>
    Task ValidarColumnasConsultaPreviaAsync(string tabla, IEnumerable<string> columnas, string alias,
        DatabaseOperationDiagnostics diagnostico, CancellationToken cancellationToken);
}

/// <summary>Adapta la resolución compartida y metadata al plan de Consulta Previa sin duplicar la política documental.</summary>
public sealed class FuenteDocumentalConsultaPreviaRepository : IFuenteDocumentalConsultaPreviaRepository
{
    private static readonly Regex Identificador = new("^[A-Za-z_][A-Za-z0-9_]{0,99}$", RegexOptions.CultureInvariant);
    private static readonly Regex Columna = new("^r\\.([A-Za-z_][A-Za-z0-9_]{0,99})$", RegexOptions.CultureInvariant);
    private readonly IDbConnectionFactory _fabrica;
    private readonly IResolucionDocumentoRadicacionRepository _resolucion;

    /// <summary>Compone lectura de metadata y resolución de identidad ya existentes.</summary>
    /// <param name="fabrica">Fábrica del alias autenticado, sin credenciales en resultados.</param>
    /// <param name="resolucion">Capacidad de SCRUM-491 para validar tabla e identidad persistidas.</param>
    public FuenteDocumentalConsultaPreviaRepository(IDbConnectionFactory fabrica, IResolucionDocumentoRadicacionRepository resolucion)
    {
        _fabrica = fabrica;
        _resolucion = resolucion;
    }

    /// <summary>Obtiene la configuración de lectura y rechaza cruces entre alias, plantilla y dirección.</summary>
    /// <param name="idPlantilla">ID positivo representable por el resolvedor compartido.</param>
    /// <param name="tipo">Entrante o saliente, sin deducir dirección desde modalidad.</param>
    /// <param name="alias">Alias autenticado al que pertenece la consulta.</param>
    /// <param name="plantilla">Configuración acreditada por el servicio o nula durante transición.</param>
    /// <param name="aliasResuelto">Alias de la configuración aportada.</param>
    /// <param name="diagnostico">Captura interna preservada en un rechazo.</param>
    /// <param name="cancellationToken">Cancelación antes y después de resolver.</param>
    /// <returns>Tabla y dirección concordantes; nunca una tabla fija por defecto.</returns>
    public async Task<PlantillaDocumentalRadicacion> AcreditarPlantillaConsultaPreviaAsync(long idPlantilla, string tipo,
        string alias, PlantillaDocumentalRadicacion? plantilla, string? aliasResuelto,
        DatabaseOperationDiagnostics diagnostico, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (idPlantilla is <= 0 or > int.MaxValue || string.IsNullOrWhiteSpace(alias))
            throw CrearRechazoDocumental(diagnostico, MotivoResolucionDocumental.ContextoInvalido);
        if (plantilla is null)
        {
            var resultado = await _resolucion.ConsultarTablaPlantillaRadicacionAsync((int)idPlantilla, alias, diagnostico,
                cancellationToken: cancellationToken);
            plantilla = resultado.Valor ?? throw CrearRechazoDocumental(diagnostico, resultado.Motivo);
        }
        else if (!string.Equals(alias, aliasResuelto, StringComparison.OrdinalIgnoreCase))
            throw CrearRechazoDocumental(diagnostico, MotivoResolucionDocumental.ContextoInvalido);
        cancellationToken.ThrowIfCancellationRequested();
        if (plantilla.IdPlantilla != idPlantilla || !Identificador.IsMatch(plantilla.Tabla)
            || !CorrespondeDireccionConsultaPrevia(plantilla.Direccion, tipo))
            throw CrearRechazoDocumental(diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
        return plantilla;
    }

    /// <summary>Contrasta identidad aportada por backend o delega su obtención al resolvedor compartido.</summary>
    /// <param name="query">Identidad y contexto de detalle internos.</param>
    /// <param name="alias">Alias autenticado actual.</param>
    /// <param name="diagnostico">Causa interna que se conserva ante rechazo.</param>
    /// <param name="cancellationToken">Cancelación de las etapas nuevas.</param>
    /// <returns>Identidad concordante con consecutivo completo, plantilla, dirección y alias.</returns>
    public async Task<IdentidadDocumentalRadicacion> AcreditarIdentidadConsultaPreviaAsync(ConsultaPreviaRadicadoDetalleQuery query,
        string alias, DatabaseOperationDiagnostics diagnostico, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (query.IdPlantilla is <= 0 or > int.MaxValue || string.IsNullOrWhiteSpace(alias))
            throw CrearRechazoDocumental(diagnostico, MotivoResolucionDocumental.ContextoInvalido);
        var identidad = query.IdentidadResuelta;
        if (identidad is null)
        {
            var resultado = await _resolucion.ConsultarIdentidadDocumentoRadicacionAsync(query.Radicado, alias, diagnostico,
                idPlantilla: (int)query.IdPlantilla, cancellationToken: cancellationToken);
            identidad = resultado.Valor ?? throw CrearRechazoDocumental(diagnostico, resultado.Motivo);
        }
        else if (!string.Equals(alias, query.AliasResuelto, StringComparison.OrdinalIgnoreCase))
            throw CrearRechazoDocumental(diagnostico, MotivoResolucionDocumental.ContextoInvalido);
        cancellationToken.ThrowIfCancellationRequested();
        if (identidad.IdDocumento <= 0 || identidad.IdPlantilla != query.IdPlantilla || !Identificador.IsMatch(identidad.Tabla)
            || !string.Equals(identidad.Consecutivo, query.Radicado, StringComparison.Ordinal)
            || !CorrespondeDireccionConsultaPrevia(identidad.Direccion, query.Tipo))
            throw CrearRechazoDocumental(diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
        return identidad;
    }

    /// <summary>Valida todas las columnas publicadas/solicitadas contra el esquema del alias, sin ocultar incompatibilidades.</summary>
    /// <param name="tabla">Tabla simple ya acreditada por backend.</param>
    /// <param name="columnas">Columnas permitidas con alias r, sin expresiones arbitrarias.</param>
    /// <param name="alias">Alias autenticado cuya metadata se consulta.</param>
    /// <param name="diagnostico">Causa principal y fallos de liberación que permanecen internos.</param>
    /// <param name="cancellationToken">Cancelación de la consulta parametrizada de metadata.</param>
    /// <returns>Tarea completada si las columnas existen; incompatibilidad o fallo se propagan controladamente.</returns>
    public async Task ValidarColumnasConsultaPreviaAsync(string tabla, IEnumerable<string> columnas, string alias,
        DatabaseOperationDiagnostics diagnostico, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Identificador.IsMatch(tabla) || string.IsNullOrWhiteSpace(alias))
            throw CrearRechazoDocumental(diagnostico, MotivoResolucionDocumental.TablaNoPermitida);
        var requeridas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var columna in columnas)
        {
            var match = Columna.Match(columna ?? string.Empty);
            if (!match.Success) throw CrearRechazoDocumental(diagnostico, MotivoResolucionDocumental.EsquemaIncompatible);
            requeridas.Add(match.Groups[1].Value);
        }
        IDbConnection? conexion = null;
        HashSet<string>? existentes = null;
        try
        {
            var esquema = _fabrica.ProviderBsd().ToLowerInvariant() switch
            {
                "mysql" or "mariadb" => "DATABASE()",
                "postgresql" => "current_schema()",
                "sqlserver" => "SCHEMA_NAME()",
                _ => throw CrearRechazoDocumental(diagnostico, MotivoResolucionDocumental.EsquemaIncompatible)
            };
            conexion = await _fabrica.GetOpenConnectionAsync(alias);
            cancellationToken.ThrowIfCancellationRequested();
            var columnasReales = await conexion.QueryAsync<string>(new CommandDefinition(
                $"SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = {esquema} AND TABLE_NAME = @tabla",
                new { tabla }, cancellationToken: cancellationToken));
            existentes = columnasReales.ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!requeridas.IsSubsetOf(existentes))
                throw CrearRechazoDocumental(diagnostico, MotivoResolucionDocumental.EsquemaIncompatible);
        }
        catch (OperationCanceledException) { throw; }
        catch (DatabaseOperationDiagnosticException) { throw; }
        catch (Exception causa)
        {
            diagnostico.Capture("read-consulta-previa-schema", causa);
            throw new DatabaseOperationDiagnosticException(diagnostico);
        }
        finally
        {
            try { conexion?.Dispose(); }
            catch (Exception secundaria) { diagnostico.CaptureSecondary("dispose-consulta-previa-schema", secundaria); }
        }
        diagnostico.ThrowIfFailed();
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Compara la dirección documental acreditada con el valor normalizado de consulta.</summary>
    /// <param name="direccion">Dirección proveniente de configuración de plantilla.</param>
    /// <param name="tipo">Valor entrante/saliente normalizado, nunca modalidad documental.</param>
    /// <returns>Verdadero sólo cuando ambos representan la misma dirección.</returns>
    private static bool CorrespondeDireccionConsultaPrevia(DireccionPlantillaRadicacion direccion, string tipo)
        => direccion == DireccionPlantillaRadicacion.Entrante && tipo == "entrante"
            || direccion == DireccionPlantillaRadicacion.Saliente && tipo == "saliente";

    /// <summary>Registra un motivo controlado cuando no existe una causa técnica previa y conserva ésta si está disponible.</summary>
    /// <param name="diagnostico">Contenedor de la causa principal que no debe reemplazarse.</param>
    /// <param name="motivo">Motivo de rechazo reconocido, sin texto del proveedor.</param>
    /// <returns>Excepción interna con diagnóstico tipado y cadena de causa preservada.</returns>
    private static DatabaseOperationDiagnosticException CrearRechazoDocumental(DatabaseOperationDiagnostics diagnostico,
        MotivoResolucionDocumental motivo)
    {
        diagnostico.Capture("consulta-previa-documental-" + motivo, null);
        return new DatabaseOperationDiagnosticException(diagnostico);
    }
}
