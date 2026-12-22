using System.Data;
using System.Reflection;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
using MiApp.Models.Models.GestionCorrespondencia.GestionSolicitud.AgentContext;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;
using MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionSolicitud.AgentContext;

/// <summary>Sesion acotada a las cinco tablas del read model; reutiliza el motor y diagnosticos compartidos.</summary>
/// <param name="conexiones">Factoria configurada de conexiones y aliases existentes.</param>
/// <param name="motor">Motor de consultas y escrituras transaccionales.</param>
internal sealed class PersistenciaContextoSolicitud(IDbConnectionFactory conexiones, IDapperCrudEngine motor)
{
    /// <summary>Abre una transaccion y conserva causa principal y rollback secundario sin publicarlos.</summary>
    /// <typeparam name="T">Resultado interno producido antes del commit.</typeparam>
    /// <param name="ambito">Ambito confiable y alias existente.</param>
    /// <param name="operacion">Trabajo que comparte conexion, transaccion y ambito.</param>
    /// <param name="cancelacion">Cancelacion observada antes de abrir y antes de confirmar.</param>
    /// <returns>Resultado solo tras commit confirmado; fallos revierten el lote.</returns>
    internal async Task<T> EjecutarTransaccionAsync<T>(StorageProcessingScope ambito, Func<Sesion, Task<T>> operacion, CancellationToken cancelacion)
    {
        SolicitudContextoReglas.ObtenerClaveAmbito(ambito);
        if (!conexiones.GetAvailableAliases().Contains(ambito.Alias, StringComparer.OrdinalIgnoreCase) ||
            !string.Equals(conexiones.ProviderBsd(), "mysql", StringComparison.OrdinalIgnoreCase))
            throw new StorageProcessingException("SOLICITUD_CONTEXTO_CONEXION_INVALIDA");
        cancelacion.ThrowIfCancellationRequested();
        using var conexion = await conexiones.GetOpenConnectionAsync(ambito.Alias).ConfigureAwait(false);
        using var transaccion = conexion.BeginTransaction(IsolationLevel.ReadCommitted);
        var diagnostico = new DatabaseOperationDiagnostics();
        try
        {
            var sesion = new Sesion(ambito, motor, conexion, transaccion, cancelacion);
            var resultado = await operacion(sesion).ConfigureAwait(false);
            cancelacion.ThrowIfCancellationRequested();
            diagnostico.AttemptCommit();
            transaccion.Commit();
            diagnostico.ConfirmCommit();
            return resultado;
        }
        catch (Exception causa)
        {
            diagnostico.Capture("solicitud-contexto.transaccion", causa);
            try { transaccion.Rollback(); }
            catch (Exception secundaria) { diagnostico.CaptureSecondary("solicitud-contexto.rollback", secundaria); }
            var error = new DatabaseOperationDiagnosticException(diagnostico);
            if (causa is OperationCanceledException && cancelacion.IsCancellationRequested)
                throw new OperationCanceledException("SOLICITUD_CONTEXTO_CANCELADO", error, cancelacion);
            throw error;
        }
    }

    /// <summary>Operaciones parametrizadas sobre recursos prestados, sin commit ni dispose propios.</summary>
    /// <param name="ambito">Ambito fijo de la transaccion.</param>
    /// <param name="motor">Motor compartido con capacidad transaccional exacta.</param>
    /// <param name="conexion">Conexion prestada, abierta.</param>
    /// <param name="transaccion">Transaccion prestada.</param>
    /// <param name="cancelacion">Token de la operacion completa.</param>
    internal sealed class Sesion(StorageProcessingScope ambito, IDapperCrudEngine motor, IDbConnection conexion,
        IDbTransaction transaccion, CancellationToken cancelacion)
    {
        internal string ClaveAmbito => SolicitudContextoReglas.ObtenerClaveAmbito(ambito).Digest;
        private IDapperCrudTransactionalEngine Escrituras => motor as IDapperCrudTransactionalEngine
            ?? throw new StorageProcessingException("SOLICITUD_CONTEXTO_MOTOR_REQUERIDO");
        private static readonly IReadOnlyDictionary<Type, string> Tablas = new Dictionary<Type, string>
        {
            [typeof(SolicitudContextoFila)] = "ra_contex_solic_context_index",
            [typeof(SolicitudDocumentoFila)] = "ra_contex_solic_document_index",
            [typeof(SolicitudFragmentoFila)] = "ra_contex_solic_document_fragment",
            [typeof(SolicitudEventoFila)] = "ra_contex_solic_document_event",
            [typeof(SolicitudCheckpointFila)] = "ra_contex_solic_checkpoint"
        };

        /// <summary>Construye opciones solo para modelos permitidos; todos los valores viajan como parametros.</summary>
        /// <typeparam name="T">Fila de una de las cinco tablas permitidas.</typeparam>
        /// <param name="filtros">Filtros de igualdad internos, con propietario ya validado para tablas hijas.</param>
        /// <returns>Opciones con alias, tabla y scope obligatorio cuando la fila posee scope_key.</returns>
        private QueryOptions CrearOpciones<T>(Dictionary<string, object> filtros)
        {
            if (!Tablas.TryGetValue(typeof(T), out var tabla)) throw new StorageProcessingException("SOLICITUD_CONTEXTO_TABLA_INVALIDA");
            if (typeof(T).GetProperty("ScopeKey") is not null) filtros["scope_key"] = ClaveAmbito;
            return new QueryOptions { TableName = tabla, DefaultAlias = ambito.Alias, Filters = filtros };
        }

        /// <summary>Lee filas bloqueadas para obtener una instantanea consistente y normaliza fechas a UTC.</summary>
        /// <typeparam name="T">Tipo fijo de fila.</typeparam>
        /// <param name="filtros">Identidad acotada a contexto o asociacion previamente validada.</param>
        /// <param name="limite">Maximo esperado mas uno para detectar desbordamiento sin truncar silenciosamente.</param>
        /// <returns>Filas materializadas; no devuelve resultados parciales por exceso.</returns>
        internal async Task<T[]> ConsultarFilasAsync<T>(Dictionary<string, object> filtros, int limite = 2001) where T : class
        {
            cancelacion.ThrowIfCancellationRequested();
            var opciones = CrearOpciones<T>(filtros);
            opciones.Limit = limite;
            opciones.RawSelect = string.Join(",", typeof(T).GetProperties().Select(p => StorageProcessingStore.Column(p.Name) + " AS " + p.Name));
            opciones.OrderByFields = [new() { Column = "id", Direction = "ASC" }];
            var resultado = await motor.GetAllBeginTransAsync<T>(opciones, conexion, transaccion, true).ConfigureAwait(false);
            ValidarResultado(resultado);
            var filas = resultado.Data.ToArray();
            if (filas.Length >= limite) throw new StorageProcessingException("SOLICITUD_CONTEXTO_LIMITE_EXCEDIDO");
            foreach (var fila in filas)
                foreach (var propiedad in typeof(T).GetProperties().Where(p => p.PropertyType == typeof(DateTime) || p.PropertyType == typeof(DateTime?)))
                    if (propiedad.GetValue(fila) is DateTime fecha) propiedad.SetValue(fila, DateTime.SpecifyKind(fecha, DateTimeKind.Utc));
            return filas;
        }

        private sealed class HoraServidor { public DateTime Valor { get; set; } }

        /// <summary>Obtiene UTC desde MySQL sin depender del reloj del worker ni recorrer filas existentes.</summary>
        /// <returns>Instante UTC usado para comparar y renovar leases en esta transacción.</returns>
        internal async Task<DateTime> ObtenerHoraServidorAsync()
        {
            cancelacion.ThrowIfCancellationRequested();
            var opciones = CrearOpciones<SolicitudEventoFila>(new() { ["id"] = 0 });
            opciones.RawSelect = "UTC_TIMESTAMP() AS Valor,COUNT(*) AS Ignorado";
            opciones.Limit = 1;
            var resultado = await motor.GetAllBeginTransAsync<HoraServidor>(opciones, conexion, transaccion, false).ConfigureAwait(false);
            ValidarResultado(resultado);
            return DateTime.SpecifyKind(resultado.Data.Single().Valor, DateTimeKind.Utc);
        }

        /// <summary>Bloquea un solo seguimiento vencido del ámbito, recuperando únicamente leases expirados.</summary>
        /// <returns>Evento pendiente elegible o null; no incluye auditorías históricas ni trabajos de otros ámbitos.</returns>
        internal async Task<SolicitudEventoFila?> ConsultarSeguimientoVencidoAsync()
        {
            cancelacion.ThrowIfCancellationRequested();
            var opciones = CrearOpciones<SolicitudEventoFila>(new() { ["event_type"] = SeguimientoIndexacionSolicitudRepository.TipoEvento });
            opciones.RawSelect = string.Join(",", typeof(SolicitudEventoFila).GetProperties().Select(p => StorageProcessingStore.Column(p.Name) + " AS " + p.Name));
            opciones.RawConditions = ["AND (event_status='pending' OR (event_status='processing' AND (lease_until IS NULL OR lease_until<=UTC_TIMESTAMP()))) AND (next_attempt_at IS NULL OR next_attempt_at<=UTC_TIMESTAMP())"];
            opciones.OrderByFields = [new() { Column = "next_attempt_at", Direction = "ASC" }, new() { Column = "id", Direction = "ASC" }];
            opciones.Limit = 1;
            var resultado = await motor.GetAllBeginTransAsync<SolicitudEventoFila>(opciones, conexion, transaccion, true).ConfigureAwait(false);
            ValidarResultado(resultado);
            return resultado.Data.SingleOrDefault();
        }

        /// <summary>Actualiza exactamente el evento de seguimiento bloqueado, sin tocar la auditoría de otros procesos.</summary>
        /// <param name="fila">Evento del ámbito cuya reserva se comprobó dentro de esta transacción.</param>
        /// <returns>Tarea completada tras modificar una única fila; conserva causa de persistencia.</returns>
        internal async Task ActualizarEventoSeguimientoAsync(SolicitudEventoFila fila)
        {
            cancelacion.ThrowIfCancellationRequested();
            if (fila.Id <= 0 || fila.ScopeKey != ClaveAmbito || fila.EventType != SeguimientoIndexacionSolicitudRepository.TipoEvento)
                throw new StorageProcessingException("SOLICITUD_INDEXACION_SEGUIMIENTO_INVALIDO");
            var opciones = CrearOpciones<SolicitudEventoFila>(new() { ["id"] = fila.Id, ["event_type"] = SeguimientoIndexacionSolicitudRepository.TipoEvento });
            opciones.UpdateValues = new() { ["event_status"] = fila.EventStatus, ["payload_json"] = fila.PayloadJson,
                ["retry_count"] = fila.RetryCount, ["error_code"] = fila.ErrorCode, ["error_message"] = null,
                ["next_attempt_at"] = fila.NextAttemptAt, ["lease_owner"] = fila.LeaseOwner, ["lease_until"] = fila.LeaseUntil,
                ["processed_at"] = fila.ProcessedAt, ["updated_at"] = fila.UpdatedAt };
            var resultado = await Escrituras.UpdateExactBeginTransV2Async(opciones, conexion, transaccion, cancelacion).ConfigureAwait(false);
            ValidarResultado(resultado);
            if (resultado.TotalRecords != 1) throw new StorageProcessingException("SOLICITUD_INDEXACION_LEASE_PERDIDO");
        }

        /// <summary>Inserta una fila permitida conservando identidad bigint y la causa privada de un fallo.</summary>
        /// <typeparam name="T">Tipo de fila registrado en la lista fija.</typeparam>
        /// <param name="fila">Fila sin identidad autoincremental asignada.</param>
        /// <returns>Identidad bigint emitida por MySQL.</returns>
        internal async Task<long> InsertarFilaAsync<T>(T fila) where T : class
        {
            cancelacion.ThrowIfCancellationRequested();
            var opciones = CrearOpciones<T>(new());
            var valores = typeof(T).GetProperties().Where(p => p.Name != "Id")
                .ToDictionary(p => StorageProcessingStore.Column(p.Name), p => p.GetValue(fila)!);
            if (valores.TryGetValue("scope_key", out var scope) && !Equals(scope, ClaveAmbito))
                throw new StorageProcessingException("SOLICITUD_CONTEXTO_AMBITO_INVALIDO");
            opciones.IdentityColumn = "id";
            opciones.ReglasValidacionCampo = valores;
            opciones.CampoParameterRegla = valores.Keys.Select(nombre => new CampoParameterRegla { Nombre = nombre, CampoTipo = new CampoTipo { Tipo = "object" } }).ToList();
            var resultado = await Escrituras.InsertLongBeginTransV2Async(opciones, conexion, transaccion, cancelacion).ConfigureAwait(false);
            ValidarResultado(resultado);
            return resultado.Data.Single();
        }

        /// <summary>Actualiza exactamente una fila por identidad y revision esperada sin sobrescribir cambios concurrentes.</summary>
        /// <typeparam name="T">Fila permitida con propiedad Id.</typeparam>
        /// <param name="fila">Nueva proyeccion completa.</param>
        /// <param name="revision">Revision que debe seguir vigente.</param>
        /// <param name="columnaRevision">context_version o revision para checkpoint.</param>
        /// <returns>Tarea completada cuando se actualizo exactamente una fila.</returns>
        internal async Task ActualizarFilaAsync<T>(T fila, long revision, string columnaRevision = "context_version") where T : class
        {
            cancelacion.ThrowIfCancellationRequested();
            if (columnaRevision is not ("context_version" or "revision")) throw new StorageProcessingException("SOLICITUD_CONTEXTO_REVISION_INVALIDA");
            var opciones = CrearOpciones<T>(new() { ["id"] = typeof(T).GetProperty("Id")!.GetValue(fila)!, [columnaRevision] = revision });
            opciones.UpdateValues = typeof(T).GetProperties().Where(p => p.Name is not ("Id" or "ScopeKey" or "CreatedAt"))
                .ToDictionary(p => StorageProcessingStore.Column(p.Name), p => p.GetValue(fila));
            var resultado = await Escrituras.UpdateExactBeginTransV2Async(opciones, conexion, transaccion, cancelacion).ConfigureAwait(false);
            ValidarResultado(resultado);
            if (resultado.TotalRecords != 1) throw new StorageProcessingException("SOLICITUD_CONTEXTO_REVISION_CONFLICTO");
        }

        /// <summary>Sustituye las referencias de una asociacion bloqueada; la auditoria anterior ya debe estar capturada.</summary>
        /// <param name="asociacion">Identidad de asociacion perteneciente al contexto y ambito bloqueados.</param>
        /// <returns>Tarea completada tras el borrado parametrizado dentro de la misma transaccion.</returns>
        internal async Task EliminarReferenciasAsync(long asociacion)
        {
            cancelacion.ThrowIfCancellationRequested();
            var motorBorrado = motor as IDapperCrudContextoTransactionEngine
                ?? throw new StorageProcessingException("SOLICITUD_CONTEXTO_MOTOR_REQUERIDO");
            var resultado = await motorBorrado.EliminarReferenciasContextoAsync(
                CrearOpciones<SolicitudFragmentoFila>(new() { ["document_context_id"] = asociacion }), conexion, transaccion, cancelacion).ConfigureAwait(false);
            ValidarResultado(resultado);
        }

        /// <summary>Convierte resultados fallidos en error controlado sin perder la causa interna cuando existe.</summary>
        /// <typeparam name="T">Tipo de resultado del motor.</typeparam>
        /// <param name="resultado">Resultado real del motor, incluido Success=false sin excepcion.</param>
        private static void ValidarResultado<T>(QueryResult<T> resultado)
        {
            if (!resultado.Success) throw new StorageProcessingException(
                resultado.ErrorKind == DatabaseErrorKind.DuplicateKey ? "SOLICITUD_CONTEXTO_DUPLICADO" : "SOLICITUD_CONTEXTO_BASE_DATOS_FALLO", resultado.Cause);
        }
    }
}
