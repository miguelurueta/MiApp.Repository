using System.Data;
using MiApp.Models.Models.Account.Preferencias.Sidebar;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Account.Preferencias.Sidebar;

/// <summary>Acceso a preferencias por propietario ya acreditado, mediante los motores existentes.</summary>
public interface IPreferenciaSidebarRepository
{
    /// <summary>Lee sin crear filas y distingue ausencia real de fallo técnico.</summary>
    /// <param name="usuarioGestionId">PK canónica acreditada.</param>
    /// <param name="aliasGestion">Alias autorizado de Gestión, nunca vacío.</param>
    /// <param name="cancelacion">Cancelación comprobada antes y después del motor existente.</param>
    /// <returns>Fila persistida o null exclusivamente por ausencia real.</returns>
    Task<PreferenciaSidebar?> ConsultarPreferenciaSidebarAsync(uint usuarioGestionId, string aliasGestion, CancellationToken cancelacion);

    /// <summary>Guarda el par bajo bloqueo del propietario y confirma antes de acreditar éxito.</summary>
    /// <param name="usuarioGestionId">PK canónica acreditada.</param>
    /// <param name="empresaId">Empresa del contexto autorizado que se revalida bajo bloqueo.</param>
    /// <param name="aliasGestion">Alias autorizado de Gestión, nunca vacío.</param>
    /// <param name="color">Código validado por el servicio.</param>
    /// <param name="patron">Código validado por el servicio.</param>
    /// <param name="revisionEsperada">Versión observada por el cliente; cero solo por ausencia.</param>
    /// <param name="cancelacion">Cancelación propagada hasta antes de confirmar la transacción.</param>
    /// <returns>Estado funcional y fila confirmada cuando corresponde; fallos conservan diagnóstico interno.</returns>
    Task<ResultadoGuardadoSidebar> GuardarPreferenciaSidebarAsync(uint usuarioGestionId, int empresaId, string aliasGestion,
        string color, string patron, int revisionEsperada, CancellationToken cancelacion);
}

/// <summary>Serializa la primera creación y ediciones con una sola conexión y transacción InnoDB.</summary>
public sealed class PreferenciaSidebarRepository : IPreferenciaSidebarRepository
{
    private const string Tabla = "ra_usuario_preferencia_sidebar";
    private readonly IDapperCrudEngine _lectura;
    private readonly IDapperCrudTransactionalEngine _escritura;
    private readonly IDbConnectionFactory _conexiones;
    private readonly TimeProvider _reloj;

    /// <summary>Reutiliza fábrica, consultas y mutaciones exactas del repositorio.</summary>
    /// <param name="lectura">Motor que preserva Cause y diferencia fallo de ausencia.</param>
    /// <param name="escritura">Mutaciones que informan filas afectadas y comparten transacción.</param>
    /// <param name="conexiones">Fábrica existente con alias autorizados.</param>
    /// <param name="reloj">Origen UTC comprobable sin depender del horario de MySQL.</param>
    public PreferenciaSidebarRepository(IDapperCrudEngine lectura, IDapperCrudTransactionalEngine escritura,
        IDbConnectionFactory conexiones, TimeProvider reloj)
    {
        _lectura = lectura; _escritura = escritura; _conexiones = conexiones; _reloj = reloj;
    }

    /// <summary>Consulta el propietario sin insertar ni adquirir bloqueo de escritura.</summary>
    /// <param name="usuarioGestionId">PK canónica positiva.</param>
    /// <param name="aliasGestion">Alias servidor registrado.</param>
    /// <param name="cancelacion">Cancelación del llamador.</param>
    /// <returns>Fila completa o null por ausencia; los fallos se propagan con Cause.</returns>
    public async Task<PreferenciaSidebar?> ConsultarPreferenciaSidebarAsync(uint usuarioGestionId, string aliasGestion, CancellationToken cancelacion)
    {
        var diagnostico = new DatabaseOperationDiagnostics();
        try
        {
            ValidarDestinoPersistencia(usuarioGestionId, aliasGestion);
            cancelacion.ThrowIfCancellationRequested();
            var resultado = await _lectura.GetAllAsync<PreferenciaSidebar>(CrearConsultaPreferencia(usuarioGestionId, aliasGestion));
            cancelacion.ThrowIfCancellationRequested();
            return ObtenerFilaUnica(resultado, "ConsultarPreferenciaSidebar");
        }
        catch (OperationCanceledException) { throw; }
        catch (DatabaseOperationDiagnosticException) { throw; }
        catch (Exception causa)
        {
            diagnostico.Capture("ConsultarPreferenciaSidebar", causa);
            throw new DatabaseOperationDiagnosticException(diagnostico);
        }
    }

    /// <summary>Protege el propietario, aplica el protocolo de revisión y acredita commit antes de devolver la fila.</summary>
    /// <param name="usuarioGestionId">PK canónica positiva.</param>
    /// <param name="empresaId">Empresa autorizada que debe conservar el propietario.</param>
    /// <param name="aliasGestion">Alias servidor registrado.</param>
    /// <param name="color">Color permitido ya validado.</param>
    /// <param name="patron">Patrón permitido ya validado.</param>
    /// <param name="revisionEsperada">Revisión entera no negativa.</param>
    /// <param name="cancelacion">Cancelación previa a commit; rollback no depende de ella.</param>
    /// <returns>Resultado confirmado o rechazo funcional sin mutación; nunca éxito de escritura incierta.</returns>
    public async Task<ResultadoGuardadoSidebar> GuardarPreferenciaSidebarAsync(uint usuarioGestionId, int empresaId, string aliasGestion,
        string color, string patron, int revisionEsperada, CancellationToken cancelacion)
    {
        var diagnostico = new DatabaseOperationDiagnostics();
        IDbConnection? conexion = null;
        IDbTransaction? transaccion = null;
        ResultadoGuardadoSidebar? resultado = null;
        var operacion = "AbrirConexionPreferenciaSidebar";
        try
        {
            ValidarDestinoPersistencia(usuarioGestionId, aliasGestion);
            cancelacion.ThrowIfCancellationRequested();
            conexion = await _conexiones.GetOpenConnectionAsync(aliasGestion);
            operacion = "IniciarTransaccionPreferenciaSidebar";
            transaccion = conexion.BeginTransaction(IsolationLevel.ReadCommitted);
            operacion = "GuardarParPreferenciaSidebar";
            resultado = await GuardarParProtegidoAsync(usuarioGestionId, empresaId, aliasGestion, color, patron,
                revisionEsperada, conexion, transaccion, cancelacion);
            cancelacion.ThrowIfCancellationRequested();
            operacion = "ConfirmarPreferenciaSidebar";
            diagnostico.AttemptCommit();
            transaccion.Commit();
            diagnostico.ConfirmCommit();
        }
        catch (Exception causa)
        {
            if (causa is DatabaseOperationDiagnosticException fallo) diagnostico = fallo.Diagnostic;
            else diagnostico.Capture(operacion, causa);
            if (transaccion is not null && !diagnostico.CommitConfirmed)
            {
                try { transaccion.Rollback(); }
                catch (Exception secundaria) { diagnostico.CaptureSecondary("RevertirPreferenciaSidebar", secundaria); }
            }
        }
        finally
        {
            LiberarRecursoPersistencia(transaccion, "LiberarTransaccionPreferenciaSidebar", diagnostico);
            LiberarRecursoPersistencia(conexion, "LiberarConexionPreferenciaSidebar", diagnostico);
        }
        diagnostico.ThrowIfFailed();
        return resultado!;
    }

    /// <summary>Compara revisión antes del contenido y relee el par escrito en la misma transacción.</summary>
    /// <param name="usuarioId">Propietario acreditado que se bloquea antes de leer la preferencia.</param>
    /// <param name="empresaId">Empresa que debe coincidir bajo bloqueo.</param>
    /// <param name="alias">Alias de Gestión autorizado.</param>
    /// <param name="color">Color validado por el caso de uso.</param>
    /// <param name="patron">Patrón validado por el caso de uso.</param>
    /// <param name="revision">Revisión esperada por el cliente.</param>
    /// <param name="conexion">Única conexión abierta del guardado.</param>
    /// <param name="transaccion">Transacción todavía sin confirmar.</param>
    /// <param name="cancelacion">Cancelación propagada a mutaciones exactas.</param>
    /// <returns>Resultado funcional todavía pendiente del commit del llamador.</returns>
    private async Task<ResultadoGuardadoSidebar> GuardarParProtegidoAsync(uint usuarioId, int empresaId, string alias,
        string color, string patron, int revision, IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        var propietario = ObtenerFilaUnica(await _lectura.GetAllBeginTransAsync<IdentidadSidebar>(new QueryOptions
        {
            TableName = "remit_dest_interno", DefaultAlias = alias,
            RawSelect = "id_Remit_Dest_Int AS UsuarioGestionId, EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA AS EmpresaId, "
                + "CASE WHEN Estado_Usuario = 1 AND (fecha_limite_acceso IS NULL OR fecha_limite_acceso >= CURRENT_DATE()) THEN 1 ELSE 0 END AS AccesoVigente",
            Filters = new() { ["id_Remit_Dest_Int"] = usuarioId }
        }, conexion, transaccion, true), "BloquearPropietarioSidebar");
        if (propietario is null || !propietario.AccesoVigente || propietario.EmpresaId != empresaId)
            return new() { Estado = EstadoGuardadoSidebar.PropietarioNoVigente };
        cancelacion.ThrowIfCancellationRequested();
        var actual = ObtenerFilaUnica(await _lectura.GetAllBeginTransAsync<PreferenciaSidebar>(
            CrearConsultaPreferencia(usuarioId, alias), conexion, transaccion, false), "ConsultarRevisionSidebar");
        if (actual is not null && actual.Revision <= 0)
            throw new InvalidOperationException("PERSISTED_REVISION_INVALID");
        if ((actual?.Revision ?? 0) != revision)
            return new() { Estado = EstadoGuardadoSidebar.RevisionEnConflicto };
        if (actual is not null && actual.SidebarColor == color && actual.SidebarPattern == patron)
            return new() { Estado = EstadoGuardadoSidebar.Guardado, Preferencia = actual };
        if (actual?.Revision == int.MaxValue)
            return new() { Estado = EstadoGuardadoSidebar.LimiteDeRevision };

        var instante = _reloj.GetUtcNow().UtcDateTime;
        instante = new DateTime(instante.Ticks - instante.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
        var siguiente = new PreferenciaSidebar { UsuarioGestionId = usuarioId, SidebarColor = color, SidebarPattern = patron,
            Revision = (actual?.Revision ?? 0) + 1, CreatedAt = actual?.CreatedAt ?? instante, UpdatedAt = instante };
        var valores = new Dictionary<string, object> { ["sidebar_color"] = color, ["sidebar_pattern"] = patron,
            ["revision"] = siguiente.Revision, ["updated_at"] = instante };
        if (actual is null)
        {
            valores["usuario_gestion_id"] = usuarioId;
            valores["created_at"] = instante;
            var insercion = new QueryOptions { TableName = Tabla, DefaultAlias = alias, ReglasValidacionCampo = valores,
                CampoParameterRegla = valores.Keys.Select(nombre => new CampoParameterRegla { Nombre = nombre, CampoTipo = new() { Tipo = "valor" } }).ToList() };
            ExigirFilaAfectada(await _escritura.InsertExactBeginTransV2Async(insercion, conexion, transaccion, cancelacion), "InsertarPreferenciaSidebar");
        }
        else
        {
            var actualizacion = new QueryOptions { TableName = Tabla, DefaultAlias = alias,
                Filters = new() { ["usuario_gestion_id"] = usuarioId, ["revision"] = revision },
                UpdateValues = valores.ToDictionary(par => par.Key, par => (object?)par.Value) };
            ExigirFilaAfectada(await _escritura.UpdateExactBeginTransV2Async(actualizacion, conexion, transaccion, cancelacion), "ActualizarPreferenciaSidebar");
        }
        var persistida = ObtenerFilaUnica(await _lectura.GetAllBeginTransAsync<PreferenciaSidebar>(
            CrearConsultaPreferencia(usuarioId, alias), conexion, transaccion, false), "ReleerPreferenciaSidebar");
        if (persistida is null || persistida.SidebarColor != siguiente.SidebarColor || persistida.SidebarPattern != siguiente.SidebarPattern
            || persistida.Revision != siguiente.Revision || persistida.CreatedAt != siguiente.CreatedAt || persistida.UpdatedAt != siguiente.UpdatedAt)
            throw new InvalidOperationException("PERSISTED_PAIR_MISMATCH");
        return new() { Estado = EstadoGuardadoSidebar.Guardado, Preferencia = persistida };
    }

    /// <summary>Construye una consulta parametrizada que no selecciona credenciales ni datos personales.</summary>
    /// <param name="usuarioId">PK canónica.</param>
    /// <param name="alias">Alias autorizado de Gestión.</param>
    /// <returns>Opciones del motor existente con las seis columnas de la preferencia.</returns>
    private static QueryOptions CrearConsultaPreferencia(uint usuarioId, string alias) => new()
    {
        TableName = Tabla, DefaultAlias = alias, Filters = new() { ["usuario_gestion_id"] = usuarioId },
        Columns = ["usuario_gestion_id AS UsuarioGestionId", "sidebar_color AS SidebarColor", "sidebar_pattern AS SidebarPattern",
            "revision AS Revision", "created_at AS CreatedAt", "updated_at AS UpdatedAt"]
    };

    /// <summary>Exige una identidad positiva y un alias explícito presente en la fábrica, sin fallback.</summary>
    /// <param name="usuarioId">PK canónica ya acreditada.</param>
    /// <param name="alias">Alias que se comprueba contra los registrados.</param>
    private void ValidarDestinoPersistencia(uint usuarioId, string alias)
    {
        if (usuarioId == 0 || string.IsNullOrWhiteSpace(alias)
            || !_conexiones.GetAvailableAliases().Contains(alias, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("PERSISTENCE_TARGET_NOT_ACCREDITED");
    }

    /// <summary>Distingue ausencia de fallo y rechaza multiplicidad en una consulta de clave única.</summary>
    /// <param name="resultado">Resultado del motor; Cause se conserva aunque Data esté vacío.</param>
    /// <param name="operacion">Nombre interno controlado de la lectura.</param>
    /// <returns>Única fila o null por ausencia comprobada.</returns>
    internal static T? ObtenerFilaUnica<T>(QueryResult<T> resultado, string operacion) where T : class
    {
        if (!resultado.Success || resultado.Data is null)
        {
            var diagnostico = new DatabaseOperationDiagnostics();
            diagnostico.Capture(operacion, new FalloResultadoSidebarException(resultado.ErrorCode, resultado.TotalRecords, resultado.Cause));
            var fallo = new DatabaseOperationDiagnosticException(diagnostico);
            fallo.Data["ResultFailed"] = true;
            fallo.Data["ResultErrorCode"] = resultado.ErrorCode;
            throw fallo;
        }
        var filas = resultado.Data.Take(2).ToArray();
        if (filas.Length > 1) throw new InvalidOperationException("UNIQUE_QUERY_RETURNED_MULTIPLE_ROWS");
        return filas.SingleOrDefault();
    }

    /// <summary>Requiere éxito y exactamente una fila; un cero exitoso no acredita persistencia.</summary>
    /// <param name="resultado">Resultado transaccional con causa preservada.</param>
    /// <param name="operacion">Nombre controlado de la escritura.</param>
    private static void ExigirFilaAfectada<T>(QueryResult<T> resultado, string operacion)
    {
        if (resultado.Success && resultado.TotalRecords == 1) return;
        var diagnostico = new DatabaseOperationDiagnostics();
        diagnostico.Capture(operacion, new FalloResultadoSidebarException(resultado.ErrorCode, resultado.TotalRecords, resultado.Cause));
        var fallo = new DatabaseOperationDiagnosticException(diagnostico);
        fallo.Data["ResultFailed"] = true;
        fallo.Data["ResultErrorCode"] = resultado.ErrorCode;
        throw fallo;
    }

    /// <summary>Libera recursos sin sustituir una causa principal ni ocultar fallos secundarios.</summary>
    /// <param name="recurso">Transacción o conexión que pertenece a esta operación.</param>
    /// <param name="operacion">Etapa interna de liberación.</param>
    /// <param name="diagnostico">Evidencia de causa principal y confirmación, conservada en memoria.</param>
    private static void LiberarRecursoPersistencia(IDisposable? recurso, string operacion, DatabaseOperationDiagnostics diagnostico)
    {
        try { recurso?.Dispose(); }
        catch (Exception secundaria) { diagnostico.CaptureSecondary(operacion, secundaria); }
    }
}
