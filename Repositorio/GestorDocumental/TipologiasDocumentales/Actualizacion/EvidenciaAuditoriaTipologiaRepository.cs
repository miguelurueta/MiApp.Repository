using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using MiApp.Models.Models.GestorDocumental.TipologiasDocumentales.Actualizacion;
using MiApp.Repository.DataAccess;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.GestorDocumental.TipologiasDocumentales.Actualizacion;

/// <summary>Lee evidencia exacta para el recuperador propio, sin ejecutar compensaciones ni cambiar registros.</summary>
public interface IEvidenciaAuditoriaTipologiaRepository
{
    /// <summary>Contrasta PK, operación e identidad; el coordinador resuelve/bloquea antes la transacción anterior.</summary>
    /// <param name="referencia">Referencia protegida del manifiesto propio y contexto acreditado.</param>
    /// <param name="conexion">Conexión nueva abierta para reconciliación.</param>
    /// <param name="transaccion">Transacción nueva que ya acredita los bloqueos de documento/inventario del protocolo.</param>
    /// <param name="cancelacion">Cancelación; no se convierte en ausencia de auditoría.</param>
    /// <returns>Evidencia coincidente, ausente o contradictoria; ausencia sola no acredita rollback de una transacción activa.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Referencia o consulta no acreditables; requiere mantener pendiente.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    Task<EvidenciaAuditoriaTipologia> ConsultarEvidenciaAuditoriaTipologiaAsync(ReferenciaAuditoriaTipologia referencia,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion);
}

/// <summary>No usa logdocuarchi como clave única ni toma el último cambio o un valor actual como evidencia de commit.</summary>
public sealed class EvidenciaAuditoriaTipologiaRepository : IEvidenciaAuditoriaTipologiaRepository
{
    private readonly IDapperCrudEngine _motor;
    private const string Operacion = "ConsultarEvidenciaAuditoriaTipologia";

    /// <summary>Recibe el motor existente para leer por la PK verificada de ra_log_inventario.</summary>
    /// <param name="motor">Motor de consultas bloqueadas sobre conexión/transacción recibidas.</param>
    public EvidenciaAuditoriaTipologiaRepository(IDapperCrudEngine motor)
    {
        _motor = motor;
    }

    /// <summary>Rechaza evidencia ambigua/corrupta y conserva el fallo de consulta como pendiente, sin inferir ausencia.</summary>
    /// <param name="referencia">PK, GUID e identidad de la operación propia que se busca confirmar.</param>
    /// <param name="conexion">Conexión nueva del recuperador.</param>
    /// <param name="transaccion">Transacción recibida después de resolver los bloqueos de la operación anterior.</param>
    /// <param name="cancelacion">Cancelación de la comprobación.</param>
    /// <returns>Estado de la evidencia exacta; no confirma por sí solo la coherencia de SQL/XML.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Fallo de consulta o referencia no válida para reconciliación.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    public async Task<EvidenciaAuditoriaTipologia> ConsultarEvidenciaAuditoriaTipologiaAsync(ReferenciaAuditoriaTipologia referencia,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            if (referencia is null || referencia.IdAuditoriaInventario <= 0 || referencia.IdOperacion == Guid.Empty
                || referencia.IdDocumento <= 0 || referencia.IdRegistroProduccionDocumental <= 0 || referencia.UsuarioId <= 0
                || string.IsNullOrWhiteSpace(referencia.NombreGabinete)
                || !Regex.IsMatch(referencia.NombreGabinete, @"\A[A-Za-z_][A-Za-z0-9_]{0,63}\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100))
                || referencia.Contexto is not ("WORKFLOW" or "RADICACION" or "PRODUCCION" or "MIGRACION")
                || conexion is null || transaccion is null)
                throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RECOVERY-PENDING", "recovery", Operacion);
            var resultado = await _motor.GetAllBeginTransAsync<AuditoriaInventarioTipologiaRow>(new QueryOptions
            {
                TableName = "ra_log_inventario",
                RawSelect = "id_tran AS IdAuditoria, ID_REGISTRO_PRODUCCION AS IdInventario, ID_USER AS UsuarioId, CAMPOS AS Campos",
                Filters = new() { ["id_tran"] = referencia.IdAuditoriaInventario }, Limit = 2, LockMode = QueryLockMode.ForUpdate
            }, conexion, transaccion, true).ConfigureAwait(false);
            cancelacion.ThrowIfCancellationRequested();
            if (!resultado.Success || resultado.Data is null)
                throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RECOVERY-PENDING", "recovery", Operacion,
                    resultado.Cause, resultado.ErrorMessage,
                    resultado.Cause is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
            var filas = resultado.Data?.Take(2).ToArray() ?? [];
            if (filas.Length == 0) return new() { Estado = EstadoEvidenciaAuditoriaTipologia.NoEncontrada };
            if (filas.Length != 1 || filas[0].IdAuditoria != referencia.IdAuditoriaInventario
                || filas[0].IdInventario != referencia.IdRegistroProduccionDocumental || filas[0].UsuarioId != referencia.UsuarioId
                || string.IsNullOrWhiteSpace(filas[0].Campos))
                return new() { Estado = EstadoEvidenciaAuditoriaTipologia.Contradictoria, MotivoControlado = "AUDIT_REFERENCE_MISMATCH" };
            return CompararContenidoAuditoria(filas[0].Campos!, referencia);
        }
        catch (OperationCanceledException) { throw; }
        catch (FalloActualizacionTipologiaException) { throw; }
        catch (Exception causa)
        {
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RECOVERY-PENDING", "recovery", Operacion, causa,
                codigoTecnico: causa is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        }
    }

    /// <summary>Comprueba el encabezado versionado sin permitir propiedades repetidas ni coerción de identificadores.</summary>
    /// <param name="campos">Detalle de auditoría interno; nunca se publica ni se registra crudo.</param>
    /// <param name="referencia">Identidad exacta esperada de la operación.</param>
    /// <returns>Coincidencia completa o contradicción; conserva la causa de un JSON inválido.</returns>
    private static EvidenciaAuditoriaTipologia CompararContenidoAuditoria(string campos, ReferenciaAuditoriaTipologia referencia)
    {
        try
        {
            using var documento = JsonDocument.Parse(campos, new JsonDocumentOptions { MaxDepth = 32 });
            var raiz = documento.RootElement;
            var nombres = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var coincide = raiz.ValueKind == JsonValueKind.Object
                && raiz.EnumerateObject().All(propiedad => nombres.Add(propiedad.Name))
                && LeerTextoAuditoria(raiz, "Formato") == FormatoAuditoriaActualizacionTipologia.Version
                && raiz.TryGetProperty("IdOperacion", out var operacion) && operacion.ValueKind == JsonValueKind.String
                && operacion.TryGetGuid(out var idOperacion) && idOperacion == referencia.IdOperacion
                && LeerEnteroAuditoria(raiz, "IdDocumento") == referencia.IdDocumento
                && LeerEnteroAuditoria(raiz, "IdRegistroProduccionDocumental") == referencia.IdRegistroProduccionDocumental
                && LeerEnteroAuditoria(raiz, "UsuarioId") == referencia.UsuarioId
                && string.Equals(LeerTextoAuditoria(raiz, "NombreGabinete"), referencia.NombreGabinete, StringComparison.OrdinalIgnoreCase)
                && LeerTextoAuditoria(raiz, "Contexto") == referencia.Contexto;
            return new()
            {
                Estado = coincide ? EstadoEvidenciaAuditoriaTipologia.Coincidente : EstadoEvidenciaAuditoriaTipologia.Contradictoria,
                MotivoControlado = coincide ? null : "AUDIT_CONTENT_MISMATCH",
                ContenidoInterno = coincide ? campos : null
            };
        }
        catch (JsonException causa)
        {
            return new() { Estado = EstadoEvidenciaAuditoriaTipologia.Contradictoria, MotivoControlado = "AUDIT_FORMAT_INVALID", Causa = causa };
        }
    }

    /// <summary>Lee una identidad entera JSON sin transformar strings o fracciones en prueba de commit.</summary>
    /// <param name="raiz">Objeto JSON de auditoría validado.</param>
    /// <param name="nombre">Propiedad fija del formato propio.</param>
    /// <returns>Entero de 64 bits acreditado o null si falta/tiene otro tipo.</returns>
    private static long? LeerEnteroAuditoria(JsonElement raiz, string nombre)
        => raiz.TryGetProperty(nombre, out var valor) && valor.ValueKind == JsonValueKind.Number && valor.TryGetInt64(out var numero) ? numero : null;

    /// <summary>Lee texto del encabezado sin coaccionar otros tipos JSON.</summary>
    /// <param name="raiz">Objeto JSON de auditoría validado.</param>
    /// <param name="nombre">Propiedad fija del formato.</param>
    /// <returns>Texto existente o null si la propiedad no es texto.</returns>
    private static string? LeerTextoAuditoria(JsonElement raiz, string nombre)
        => raiz.TryGetProperty(nombre, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;
}
