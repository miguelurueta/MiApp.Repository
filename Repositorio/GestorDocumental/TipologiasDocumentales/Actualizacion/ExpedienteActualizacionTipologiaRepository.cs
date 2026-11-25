using System.Data;
using System.Globalization;
using MiApp.Models.Models.GestorDocumental.TipologiasDocumentales.Actualizacion;
using MiApp.Repository.DataAccess;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.GestorDocumental.TipologiasDocumentales.Actualizacion;

/// <summary>Comprueba todas las asociaciones y determina qué índices/XML existentes participan en la mutación.</summary>
public interface IExpedienteActualizacionTipologiaRepository
{
    /// <summary>Une vínculo directo e índices; la ausencia acreditada devuelve lista vacía sin bloquear ni crear datos.</summary>
    /// <param name="documento">Documento e inventario acreditados en el contexto autorizado.</param>
    /// <param name="conexion">Conexión abierta de la operación.</param>
    /// <param name="transaccion">Transacción recibida que mantiene las asociaciones bloqueadas.</param>
    /// <param name="cancelacion">Cancelación comprobada antes y después de cada lectura.</param>
    /// <returns>Todos los expedientes disponibles y sus representaciones aplicables, o lista vacía sin expediente.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Referencia rota, expediente no disponible, ambigüedad o consulta fallida.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    Task<IReadOnlyList<ExpedienteActualizacionTipologia>> ResolverExpedientesDisponiblesAsync(
        DocumentoInventarioTipologia documento, IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion);
}

/// <summary>No descarta un vínculo directo porque exista otro por índice ni reutiliza la selección First del writer anterior.</summary>
public sealed class ExpedienteActualizacionTipologiaRepository : IExpedienteActualizacionTipologiaRepository
{
    private readonly IDapperCrudEngine _motor;
    private const string Operacion = "ResolverExpedientesDisponibles";

    /// <summary>Recibe el motor SQL existente sin alterar componentes de almacenamiento o sus resolutores.</summary>
    /// <param name="motor">Motor de consultas sobre la transacción recibida.</param>
    public ExpedienteActualizacionTipologiaRepository(IDapperCrudEngine motor)
    {
        _motor = motor;
    }

    /// <summary>Exige disponibilidad de cada expediente y conserva una asociación única por índice.</summary>
    /// <param name="documento">Identidad de documento e inventario con vínculo directo ya leído.</param>
    /// <param name="conexion">Conexión abierta al alias documental acreditado.</param>
    /// <param name="transaccion">Transacción activa del caso de uso.</param>
    /// <param name="cancelacion">Cancelación de la operación.</param>
    /// <returns>Conjunto completo ordenado por expediente; una lista vacía acredita ausencia de asociaciones.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Alguna asociación o representación no puede acreditarse.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    public async Task<IReadOnlyList<ExpedienteActualizacionTipologia>> ResolverExpedientesDisponiblesAsync(
        DocumentoInventarioTipologia documento, IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            if (documento is null || documento.Inventario.IdRegistroProduccionDocumental <= 0
                || documento.Inventario.IdExpedienteDirecto < 0)
                throw CrearRechazoExpediente("TIPDOC-UPD-RELATION-INCONSISTENT");
            var indices = await ConsultarAsociacionesExpedienteAsync<IndiceExpedienteTipologiaRow>(new QueryOptions
            {
                TableName = "ra_cert_indice_expediente",
                RawSelect = "id_cert_indice_expediente AS IdIndice, registro_producion_documental_ID_REGISTRO_PRODUCION_DOCUMENTAL AS IdInventario, expediente_archivo_ID_EXPEDIENTE AS IdExpediente, Tipologia_documental AS TipologiaDocumental",
                Filters = new() { ["registro_producion_documental_ID_REGISTRO_PRODUCION_DOCUMENTAL"] = documento.Inventario.IdRegistroProduccionDocumental }
            }, conexion, transaccion, cancelacion).ConfigureAwait(false);
            if (indices.Any(x => x.IdIndice <= 0 || x.IdInventario != documento.Inventario.IdRegistroProduccionDocumental || x.IdExpediente is not > 0)
                || indices.Select(x => x.IdIndice).Distinct().Count() != indices.Count
                || indices.GroupBy(x => x.IdExpediente).Any(grupo => grupo.Count() != 1))
                throw CrearRechazoExpediente("TIPDOC-UPD-RELATION-INCONSISTENT");
            var ids = indices.Select(x => x.IdExpediente!.Value).ToHashSet();
            if (documento.Inventario.IdExpedienteDirecto is > 0) ids.Add(documento.Inventario.IdExpedienteDirecto.Value);
            if (ids.Count == 0) return [];
            var resultado = new List<ExpedienteActualizacionTipologia>();
            foreach (var id in ids.Order())
            {
                var expedientes = await ConsultarAsociacionesExpedienteAsync<DisponibilidadExpedienteTipologiaRow>(new QueryOptions
                {
                    TableName = "expediente_archivo",
                    RawSelect = "ID_EXPEDIENTE AS IdExpediente, ESTADO_EXPEDIENTE AS Estado, estado_expediente_electronico AS EstadoElectronico, ID_DISCO AS IdDisco",
                    Filters = new() { ["ID_EXPEDIENTE"] = id }, Limit = 2
                }, conexion, transaccion, cancelacion).ConfigureAwait(false);
                if (expedientes.Count != 1 || expedientes[0].IdExpediente != id)
                    throw CrearRechazoExpediente("TIPDOC-UPD-RELATION-INCONSISTENT");
                var expediente = expedientes[0];
                if (expediente.Estado != 1) throw CrearRechazoExpediente("TIPDOC-UPD-EXPEDIENTE-UNAVAILABLE");
                if (expediente.EstadoElectronico is not (0 or 1 or 2) || expediente.IdDisco < 0)
                    throw CrearRechazoExpediente("TIPDOC-UPD-RESTRICTION-CHECK-FAILED");
                var indice = indices.SingleOrDefault(x => x.IdExpediente == id);
                var aplicaXml = expediente.EstadoElectronico == 2;
                if (aplicaXml && indice is null) throw CrearRechazoExpediente("TIPDOC-UPD-RELATION-INCONSISTENT");
                var ruta = aplicaXml
                    ? await ResolverRutaXmlExpedienteAsync(expediente, conexion, transaccion, cancelacion).ConfigureAwait(false)
                    : null;
                resultado.Add(new()
                {
                    IdExpediente = id, TieneVinculoDirecto = documento.Inventario.IdExpedienteDirecto == id,
                    Indice = indice, AplicaXml = aplicaXml, RutaXml = ruta
                });
            }
            return resultado;
        }
        catch (OperationCanceledException) { throw; }
        catch (FalloActualizacionTipologiaException) { throw; }
        catch (Exception causa)
        {
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "restrictions", Operacion, causa,
                codigoTecnico: causa is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        }
    }

    /// <summary>Exige una ruta de configuración inequívoca y forma el nombre existente del XML, sin crear carpetas ni archivos.</summary>
    /// <param name="expediente">Identidad y disco del expediente acreditado.</param>
    /// <param name="conexion">Conexión abierta de la operación.</param>
    /// <param name="transaccion">Transacción que conserva la lectura de configuración.</param>
    /// <param name="cancelacion">Cancelación de la operación.</param>
    /// <returns>Ruta absoluta canónica, interna al caso de uso y nunca publicada en HTTP.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Ruta/disco ausentes, múltiples o no utilizables.</exception>
    private async Task<string> ResolverRutaXmlExpedienteAsync(DisponibilidadExpedienteTipologiaRow expediente,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        var rutas = await ConsultarAsociacionesExpedienteAsync<RutaExpedienteTipologiaRow>(new QueryOptions
        {
            TableName = "ra_ruta_expediente", RawSelect = "DISCO AS Disco, RUTA AS Ruta", Limit = 2,
            Filters = expediente.IdDisco is > 0 ? new() { ["DISCO"] = expediente.IdDisco.Value } : new()
        }, conexion, transaccion, cancelacion).ConfigureAwait(false);
        if (rutas.Count != 1 || rutas[0].Disco is not > 0 || string.IsNullOrWhiteSpace(rutas[0].Ruta)
            || (expediente.IdDisco is > 0 && rutas[0].Disco != expediente.IdDisco))
            throw CrearRechazoExpediente("TIPDOC-UPD-CONFIGURATION-INVALID");
        var rutaBase = rutas[0].Ruta!.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        if (!Path.IsPathFullyQualified(rutaBase)) throw CrearRechazoExpediente("TIPDOC-UPD-CONFIGURATION-INVALID");
        return Path.GetFullPath(Path.Combine(rutaBase, rutas[0].Disco!.Value.ToString("D9", CultureInfo.InvariantCulture),
            expediente.IdExpediente.ToString("D9", CultureInfo.InvariantCulture) + ".xml"));
    }

    /// <summary>Lee asociaciones/configuración con el motor existente y conserva causas de resultados fallidos.</summary>
    /// <typeparam name="TFila">Proyección de la consulta de asociación o configuración.</typeparam>
    /// <param name="consulta">Consulta fija con valores parametrizados.</param>
    /// <param name="conexion">Conexión abierta recibida.</param>
    /// <param name="transaccion">Transacción activa del caso de uso.</param>
    /// <param name="cancelacion">Cancelación comprobada alrededor del motor.</param>
    /// <returns>Filas de todas las asociaciones o cardinalidad acotada de una identidad/configuración.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Fallo de lectura, sin interpretarlo como ausencia de expediente.</exception>
    private async Task<IReadOnlyList<TFila>> ConsultarAsociacionesExpedienteAsync<TFila>(QueryOptions consulta,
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

    /// <summary>Identifica el rechazo sin publicar rutas físicas ni datos del expediente.</summary>
    /// <param name="codigo">Código funcional controlado del rechazo.</param>
    /// <returns>Fallo con etapa/operación controladas y sin causa técnica inventada.</returns>
    private static FalloActualizacionTipologiaException CrearRechazoExpediente(string codigo)
        => new(codigo, "restrictions", Operacion);
}
