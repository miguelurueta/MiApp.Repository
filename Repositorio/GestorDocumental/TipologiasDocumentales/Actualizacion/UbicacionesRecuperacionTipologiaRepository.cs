using System.Data;
using System.Globalization;
using MiApp.Models.Models.GestorDocumental.TipologiasDocumentales.Actualizacion;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.TipologiasDocumentales.Actualizacion;

/// <summary>Obtiene únicamente ubicaciones reales de configuración para el barrido propio de tipologías.</summary>
public interface IUbicacionesRecuperacionTipologiaRepository
{
    /// <summary>Enumera aliases configurados; no toma aliases de un journal no acreditado.</summary>
    /// <returns>Aliases de la fábrica existente, sin cadenas de conexión.</returns>
    IReadOnlyList<string> ConsultarAliasesConfigurados();
    /// <summary>Lee configuración de índices existente sin crear rutas, archivos ni tablas.</summary>
    /// <param name="alias">Alias configurado seleccionado por el módulo, no por el manifiesto.</param>
    /// <param name="cancelacion">Cancelación del barrido operativo.</param>
    /// <returns>Ubicaciones canónicas; vacío si el alias no contiene la tabla documental.</returns>
    Task<IReadOnlyList<UbicacionRecuperacionTipologia>> ConsultarUbicacionesConfiguradasAsync(string alias, CancellationToken cancelacion);
}

/// <summary>Reutiliza el motor y la configuración existentes; no modifica almacenamiento ni su esquema.</summary>
public sealed class UbicacionesRecuperacionTipologiaRepository : IUbicacionesRecuperacionTipologiaRepository
{
    private readonly IDbConnectionFactory _conexiones;
    private readonly IDapperCrudEngine _motor;

    /// <summary>Recibe el catálogo de aliases y las consultas parametrizadas existentes.</summary>
    /// <param name="conexiones">Fábrica de conexiones configuradas en servidor.</param>
    /// <param name="motor">Motor que conserva causa y distingue fallo de colección vacía.</param>
    public UbicacionesRecuperacionTipologiaRepository(IDbConnectionFactory conexiones, IDapperCrudEngine motor)
    { _conexiones = conexiones; _motor = motor; }

    /// <summary>Obtiene aliases únicos para explorar tablas documentales sin publicar sus credenciales.</summary>
    /// <returns>Catálogo ordenado de aliases configurados.</returns>
    public IReadOnlyList<string> ConsultarAliasesConfigurados() =>
        _conexiones.GetAvailableAliases().Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>Exige configuración inequívoca y transaccional antes de derivar las carpetas por disco.</summary>
    /// <param name="alias">Alias presente en el catálogo del servidor.</param>
    /// <param name="cancelacion">Cancelación propagada sin convertirla en ausencia.</param>
    /// <returns>Carpetas XML acreditadas; no crea aquellas que todavía no existen.</returns>
    public async Task<IReadOnlyList<UbicacionRecuperacionTipologia>> ConsultarUbicacionesConfiguradasAsync(string alias, CancellationToken cancelacion)
    {
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            if (!ConsultarAliasesConfigurados().Contains(alias, StringComparer.OrdinalIgnoreCase)) throw new InvalidOperationException("TIPDOC_ALIAS_UNACCREDITED");
            using var conexion = await _conexiones.GetOpenConnectionAsync(alias).ConfigureAwait(false);
            using var transaccion = conexion.BeginTransaction(IsolationLevel.ReadCommitted);
            var tablas = await _motor.GetAllBeginTransAsync<MotorTablaTipologiaRow>(new QueryOptions
            {
                TableName = "information_schema.TABLES", RawSelect = "ENGINE AS Motor",
                RawConditions = ["WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME=@tabla"], RawParameters = new() { ["tabla"] = "ra_ruta_expediente" }, Limit = 2
            }, conexion, transaccion, false).ConfigureAwait(false);
            if (!tablas.Success || tablas.Data is null) throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RECOVERY-PENDING", "recovery", "ConsultarUbicacionesRecuperacionTipologia", tablas.Cause, tablas.ErrorMessage);
            var motores = tablas.Data.ToArray();
            if (motores.Length == 0) return [];
            if (motores.Length != 1 || !string.Equals(motores[0].Motor, "InnoDB", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("TIPDOC_ROUTE_ENGINE_INVALID");
            var rutas = await _motor.GetAllBeginTransAsync<RutaExpedienteTipologiaRow>(new QueryOptions
            { TableName = "ra_ruta_expediente", RawSelect = "DISCO AS Disco, RUTA AS Ruta", LockMode = QueryLockMode.ForUpdate }, conexion, transaccion, true).ConfigureAwait(false);
            cancelacion.ThrowIfCancellationRequested();
            if (!rutas.Success || rutas.Data is null) throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RECOVERY-PENDING", "recovery", "ConsultarUbicacionesRecuperacionTipologia", rutas.Cause, rutas.ErrorMessage);
            var resultado = new List<UbicacionRecuperacionTipologia>();
            var discos = new HashSet<long>();
            foreach (var ruta in rutas.Data)
            {
                if (ruta.Disco is not > 0 || !discos.Add(ruta.Disco.Value) || string.IsNullOrWhiteSpace(ruta.Ruta)) throw new InvalidOperationException("TIPDOC_ROUTE_INVALID");
                var raiz = ruta.Ruta.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
                if (!Path.IsPathFullyQualified(raiz)) throw new InvalidOperationException("TIPDOC_ROUTE_INVALID");
                resultado.Add(new(alias, Path.GetFullPath(Path.Combine(raiz, ruta.Disco.Value.ToString("D9", CultureInfo.InvariantCulture)))));
            }
            return resultado;
        }
        catch (OperationCanceledException) { throw; }
        catch (FalloActualizacionTipologiaException) { throw; }
        catch (Exception causa) { throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RECOVERY-PENDING", "recovery", "ConsultarUbicacionesRecuperacionTipologia", causa); }
    }
}
