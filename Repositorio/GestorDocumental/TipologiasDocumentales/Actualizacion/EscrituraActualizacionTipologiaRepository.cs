using System.Data;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MiApp.Models.Models.GestorDocumental.TipologiasDocumentales.Actualizacion;
using MiApp.Repository.DataAccess;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.GestorDocumental.TipologiasDocumentales.Actualizacion;

/// <summary>Escribe únicamente el delta de tipología y sus auditorías, conservando la transacción del coordinador.</summary>
public interface IEscrituraActualizacionTipologiaRepository
{
    /// <summary>Revalida los registros bloqueados, aplica el plan y obtiene la auditoría exacta sin confirmar SQL.</summary>
    /// <param name="plan">Delta interno con clasificación anterior y destino acreditados por el caso de uso.</param>
    /// <param name="expedientes">Conjunto completo revalidado de asociaciones, sin crear índices ausentes.</param>
    /// <param name="auditoria">Identidad y fecha de operación generadas o acreditadas por servidor.</param>
    /// <param name="cambiaXml">El preparador comprobó un cambio XML aunque las representaciones SQL ya coincidan.</param>
    /// <param name="conexion">Conexión documental abierta del coordinador.</param>
    /// <param name="transaccion">Transacción activa recibida; el llamador debe resolverla también ante cualquier excepción.</param>
    /// <param name="cancelacion">Cancelación antes y después de las llamadas SQL.</param>
    /// <returns>Sin cambio o referencia exacta de auditoría todavía no confirmada.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Conflicto, esquema incompatible o fallo de persistencia con causa interna.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada; no acredita rollback.</exception>
    Task<ResultadoEscrituraTipologia> AplicarCambiosTipologiaAsync(PlanMutacionTipologiaDocumental plan,
        IReadOnlyList<ExpedienteActualizacionTipologia> expedientes, ContextoAuditoriaTipologia auditoria,
        bool cambiaXml, IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion);
}

/// <summary>Reutiliza los motores existentes y mantiene separados tipología, almacenamiento y decisión de commit.</summary>
public sealed class EscrituraActualizacionTipologiaRepository : IEscrituraActualizacionTipologiaRepository
{
    private readonly IDapperCrudEngine _lectura;
    private readonly IDapperCrudTransactionalEngine _escritura;
    private readonly IDocumentoInventarioTipologiaRepository _documentos;
    private const string Operacion = "AplicarCambiosTipologia";

    /// <summary>Recibe capacidades existentes de lectura, escritura y acreditación documental sin alterar sus implementaciones.</summary>
    /// <param name="lectura">Motor de consultas sobre la misma transacción.</param>
    /// <param name="escritura">Motor que conserva causa y número exacto de filas en mutaciones.</param>
    /// <param name="documentos">Lector que exige gabinete registrado y documento/inventario existentes.</param>
    public EscrituraActualizacionTipologiaRepository(IDapperCrudEngine lectura, IDapperCrudTransactionalEngine escritura,
        IDocumentoInventarioTipologiaRepository documentos)
    {
        _lectura = lectura;
        _escritura = escritura;
        _documentos = documentos;
    }

    /// <summary>Aplica valores previamente acreditados e inserta ambas auditorías sin abrir ni confirmar otra transacción.</summary>
    /// <param name="plan">Estado anterior y destino interno que se contrastan con las filas actuales.</param>
    /// <param name="expedientes">Todas las asociaciones ya comprobadas por el lector de restricciones.</param>
    /// <param name="auditoria">Datos del actor y operación resueltos por servidor.</param>
    /// <param name="cambiaXml">Existe un cambio puntual XML comprobado por el preparador.</param>
    /// <param name="conexion">Conexión abierta recibida.</param>
    /// <param name="transaccion">Transacción recibida; no se confirma ni revierte dentro de este repositorio.</param>
    /// <param name="cancelacion">Cancelación propagada al motor transaccional.</param>
    /// <returns>Referencia de la auditoría exacta o ausencia de mutación acreditada.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">No se puede acreditar el delta o persistirlo completamente.</exception>
    /// <exception cref="OperationCanceledException">Cancelación propagada sin inventar una resolución transaccional.</exception>
    public async Task<ResultadoEscrituraTipologia> AplicarCambiosTipologiaAsync(PlanMutacionTipologiaDocumental plan,
        IReadOnlyList<ExpedienteActualizacionTipologia> expedientes, ContextoAuditoriaTipologia auditoria,
        bool cambiaXml, IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            ValidarPlanAuditable(plan, expedientes, auditoria, cambiaXml, conexion, transaccion);
            var anterior = plan.Anterior;
            await ComprobarEstadoDocumentoAsync(anterior, anterior.Gabinete, anterior.Inventario,
                auditoria.Radicado, conexion, transaccion, cancelacion).ConfigureAwait(false);
            var indices = expedientes.Where(x => x.Indice is not null).Select(x => x.Indice!).OrderBy(x => x.IdIndice).ToArray();
            await ComprobarIndicesAsync(indices, anterior.IdRegistroProduccionDocumental, conexion, transaccion, cancelacion).ConfigureAwait(false);
            var textoIndice = plan.InventarioDestino.DescripcionTipologia ?? string.Empty;
            var indicesModificados = indices.Where(x => !string.Equals(x.TipologiaDocumental, textoIndice, StringComparison.Ordinal)).ToArray();
            var cambiaGabinete = anterior.Gabinete != plan.GabineteDestino;
            var cambiaInventario = anterior.Inventario != plan.InventarioDestino;
            if (!cambiaGabinete && !cambiaInventario && indicesModificados.Length == 0 && !cambiaXml)
                return new() { CambioAplicado = false };

            var valoresGabinete = CrearValoresClasificacion(plan.GabineteDestino, inventario: false, plan.Modo, anterior.GabineteIncluyeNombreArea);
            var valoresInventario = CrearValoresClasificacion(plan.InventarioDestino, inventario: true, plan.Modo);
            var valoresIndice = new Dictionary<string, object> { ["Tipologia_documental"] = textoIndice };
            var detalle = JsonSerializer.Serialize(new
            {
                Formato = FormatoAuditoriaActualizacionTipologia.Version, auditoria.IdOperacion,
                anterior.IdDocumento, anterior.IdRegistroProduccionDocumental, anterior.NombreGabinete,
                auditoria.UsuarioId, auditoria.Contexto, plan.Modo, plan.IdRegla,
                Anterior = new { anterior.Gabinete, anterior.Inventario, Indices = indices.Select(x => new { x.IdIndice, x.IdExpediente, x.TipologiaDocumental }) },
                Nuevo = new { Gabinete = plan.GabineteDestino, Inventario = plan.InventarioDestino, TipologiaIndice = textoIndice },
                CambiaXml = cambiaXml
            });
            var valoresAuditoria = new Dictionary<string, object>
            {
                ["desc_op"] = "Actualización de tipología documental", ["USER_OPER"] = auditoria.LoginUsuario,
                ["ID_USER"] = auditoria.UsuarioId, ["DATE_TRANS"] = auditoria.FechaOperacion.Date,
                ["ID_REGISTRO_PRODUCCION"] = anterior.IdRegistroProduccionDocumental, ["CAMPOS"] = detalle,
                ["IP_TRANS"] = null!, ["HORA_REGISTRO"] = auditoria.FechaOperacion.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                ["MODULO_REGISTRO"] = auditoria.Contexto
            };
            var valoresLog = new Dictionary<string, object>(valoresAuditoria);
            valoresLog.Remove("ID_USER");
            valoresLog.Remove("ID_REGISTRO_PRODUCCION");
            valoresLog["id_tran"] = anterior.IdDocumento;
            valoresLog["GABINETE"] = anterior.NombreGabinete;
            valoresLog["RUT_DOCU"] = null!;
            valoresLog["RADICADO"] = auditoria.Radicado;
            valoresLog["ID_TAREA_WF"] = auditoria.IdTareaWorkflow;
            valoresLog["ID_RUTA_WF"] = auditoria.IdRutaWorkflow;
            valoresLog["USER_PROPIETARIO"] = null!;
            valoresLog["TIPOLOGIA_DOCUMENTAL"] = plan.InventarioDestino.DescripcionTipologia!;

            // Valida todas las escrituras antes de la primera mutación, incluso con sql_mode permisivo.
            await ValidarEscrituraFisicaAsync(anterior.NombreGabinete, valoresGabinete, conexion, transaccion, cancelacion).ConfigureAwait(false);
            await ValidarEscrituraFisicaAsync("registro_producion_documental", valoresInventario, conexion, transaccion, cancelacion).ConfigureAwait(false);
            if (indicesModificados.Length > 0)
                await ValidarEscrituraFisicaAsync("ra_cert_indice_expediente", valoresIndice, conexion, transaccion, cancelacion).ConfigureAwait(false);
            await ValidarEscrituraFisicaAsync("ra_log_inventario", valoresAuditoria, conexion, transaccion, cancelacion).ConfigureAwait(false);
            await ValidarEscrituraFisicaAsync("logdocuarchi", valoresLog, conexion, transaccion, cancelacion).ConfigureAwait(false);

            if (cambiaGabinete)
                await ActualizarFilaExactaAsync(anterior.NombreGabinete, new() { ["ID"] = anterior.IdDocumento }, valoresGabinete, conexion, transaccion, cancelacion).ConfigureAwait(false);
            if (cambiaInventario)
                await ActualizarFilaExactaAsync("registro_producion_documental", new()
                {
                    ["ID_REGISTRO_PRODUCION_DOCUMENTAL"] = anterior.IdRegistroProduccionDocumental,
                    ["ID_DOCUMENTO_DOCUARCHI_ALMACEN"] = anterior.IdDocumento, ["NOMBRE_GABINETE"] = anterior.NombreGabinete
                }, valoresInventario, conexion, transaccion, cancelacion).ConfigureAwait(false);
            foreach (var indice in indicesModificados)
                await ActualizarFilaExactaAsync("ra_cert_indice_expediente", new()
                {
                    ["id_cert_indice_expediente"] = indice.IdIndice,
                    ["registro_producion_documental_ID_REGISTRO_PRODUCION_DOCUMENTAL"] = anterior.IdRegistroProduccionDocumental,
                    ["expediente_archivo_ID_EXPEDIENTE"] = indice.IdExpediente!.Value
                }, valoresIndice, conexion, transaccion, cancelacion).ConfigureAwait(false);
            await ComprobarEstadoDocumentoAsync(anterior, plan.GabineteDestino, plan.InventarioDestino,
                auditoria.Radicado, conexion, transaccion, cancelacion).ConfigureAwait(false);
            var indicesDestino = indices.Select(x => new IndiceExpedienteTipologiaRow
            {
                IdIndice = x.IdIndice, IdInventario = x.IdInventario, IdExpediente = x.IdExpediente, TipologiaDocumental = textoIndice
            }).ToArray();
            await ComprobarIndicesAsync(indicesDestino, anterior.IdRegistroProduccionDocumental, conexion, transaccion, cancelacion).ConfigureAwait(false);

            var insercionLog = CrearInsercion("logdocuarchi", valoresLog);
            insercionLog.IdentityColumn = "Id_log_docuarchi";
            var resultadoLog = await _escritura.InsertLongBeginTransV2Async(insercionLog, conexion, transaccion, cancelacion).ConfigureAwait(false);
            ComprobarResultadoMutacion(resultadoLog);
            var identidadesLog = resultadoLog.Data.Take(2).ToArray();
            if (resultadoLog.TotalRecords != 1 || identidadesLog.Length != 1 || identidadesLog[0] <= 0) throw CrearFallo("TIPDOC-UPD-PERSISTENCE-FAILED");
            var resultadoAuditoria = await _escritura.InsertLongBeginTransV2Async(CrearInsercion("ra_log_inventario", valoresAuditoria), conexion, transaccion, cancelacion).ConfigureAwait(false);
            ComprobarResultadoMutacion(resultadoAuditoria);
            var identidades = resultadoAuditoria.Data.Take(2).ToArray();
            if (resultadoAuditoria.TotalRecords != 1 || identidades.Length != 1 || identidades[0] <= 0) throw CrearFallo("TIPDOC-UPD-PERSISTENCE-FAILED");
            await ComprobarAuditoriasPersistidasAsync(identidades[0], identidadesLog[0], plan, auditoria, detalle, conexion, transaccion, cancelacion).ConfigureAwait(false);
            cancelacion.ThrowIfCancellationRequested();
            return new()
            {
                CambioAplicado = true, Auditoria = new()
                {
                    IdAuditoriaInventario = identidades[0], IdOperacion = auditoria.IdOperacion,
                    IdDocumento = anterior.IdDocumento, IdRegistroProduccionDocumental = anterior.IdRegistroProduccionDocumental,
                    NombreGabinete = anterior.NombreGabinete, UsuarioId = auditoria.UsuarioId, Contexto = auditoria.Contexto
                }
            };
        }
        catch (OperationCanceledException) { throw; }
        catch (FalloActualizacionTipologiaException) { throw; }
        catch (Exception causa)
        {
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-PERSISTENCE-FAILED", "persistence", Operacion, causa,
                codigoTecnico: causa is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        }
    }

    /// <summary>Relee ambas auditorías y rechaza conversiones silenciosas o cambios introducidos al guardar.</summary>
    /// <param name="idAuditoria">PK de inventario devuelta por la inserción actual.</param>
    /// <param name="idLogDocumento">Autoincremental para localizar la fila documental por su índice; no es prueba de commit.</param>
    /// <param name="plan">Identidad y tipología esperadas.</param>
    /// <param name="auditoria">Actor, contexto y fecha acreditados.</param>
    /// <param name="detalle">JSON exacto anterior/nuevo, sin contenido XML.</param>
    /// <param name="conexion">Conexión recibida.</param>
    /// <param name="transaccion">Transacción recibida que todavía no debe confirmarse.</param>
    /// <param name="cancelacion">Cancelación comprobada.</param>
    /// <returns>Tarea completada solo si las dos filas conservan los datos requeridos.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Auditoría ausente, múltiple o con valores distintos.</exception>
    private async Task ComprobarAuditoriasPersistidasAsync(long idAuditoria, long idLogDocumento, PlanMutacionTipologiaDocumental plan,
        ContextoAuditoriaTipologia auditoria, string detalle, IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        const string comunes = "desc_op AS Descripcion, USER_OPER AS Usuario, DATE_TRANS AS Fecha, CAMPOS AS Campos, IP_TRANS AS Ip, HORA_REGISTRO AS Hora, MODULO_REGISTRO AS Modulo";
        var inventario = await ConsultarFilasAsync<AuditoriaEscrituraTipologiaRow>(new()
        {
            TableName = "ra_log_inventario", RawSelect = comunes + ", ID_USER AS UsuarioId, ID_REGISTRO_PRODUCCION AS IdInventario",
            Filters = new() { ["id_tran"] = idAuditoria }, Limit = 2
        }, conexion, transaccion, true, cancelacion).ConfigureAwait(false);
        var documento = await ConsultarFilasAsync<AuditoriaEscrituraTipologiaRow>(new()
        {
            TableName = "logdocuarchi", RawSelect = comunes + ", id_tran AS IdDocumento, GABINETE AS Gabinete, RUT_DOCU AS Ruta, RADICADO AS Radicado, ID_TAREA_WF AS IdTarea, ID_RUTA_WF AS IdRuta, USER_PROPIETARIO AS Propietario, TIPOLOGIA_DOCUMENTAL AS Tipologia",
            Filters = new() { ["Id_log_docuarchi"] = idLogDocumento, ["id_tran"] = plan.Anterior.IdDocumento, ["CAMPOS"] = detalle }, Limit = 2
        }, conexion, transaccion, true, cancelacion).ConfigureAwait(false);
        if (inventario.Count != 1 || documento.Count != 1
            || inventario[0].UsuarioId != auditoria.UsuarioId || inventario[0].IdInventario != plan.Anterior.IdRegistroProduccionDocumental
            || documento[0].IdDocumento != plan.Anterior.IdDocumento || documento[0].Gabinete != plan.Anterior.NombreGabinete
            || documento[0].Radicado != auditoria.Radicado || documento[0].IdTarea != auditoria.IdTareaWorkflow
            || documento[0].IdRuta != auditoria.IdRutaWorkflow || documento[0].Ruta is not null || documento[0].Propietario is not null
            || documento[0].Tipologia != plan.InventarioDestino.DescripcionTipologia
            || inventario.Concat(documento).Any(x => x.Campos != detalle || x.Usuario != auditoria.LoginUsuario
                || x.Fecha != auditoria.FechaOperacion.Date || x.Hora != auditoria.FechaOperacion.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                || x.Modulo != auditoria.Contexto || x.Descripcion != "Actualización de tipología documental" || x.Ip is not null))
            throw CrearFallo("TIPDOC-UPD-PERSISTENCE-FAILED");
    }

    /// <summary>Impide deltas ajenos al modo funcional y referencias de auditoría que no pertenecen al recurso.</summary>
    /// <param name="plan">Plan interno de mutación.</param>
    /// <param name="expedientes">Asociaciones ya acreditadas.</param>
    /// <param name="auditoria">Actor, operación y contexto acreditados.</param>
    /// <param name="cambiaXml">Cambio XML comprobado.</param>
    /// <param name="conexion">Conexión que debe estar abierta.</param>
    /// <param name="transaccion">Transacción que debe pertenecer a la conexión.</param>
    /// <exception cref="FalloActualizacionTipologiaException">Entrada interna inconsistente.</exception>
    private static void ValidarPlanAuditable(PlanMutacionTipologiaDocumental plan, IReadOnlyList<ExpedienteActualizacionTipologia> expedientes,
        ContextoAuditoriaTipologia auditoria, bool cambiaXml, IDbConnection conexion, IDbTransaction transaccion)
    {
        if (plan?.Anterior is not { IdDocumento: > 0, IdRegistroProduccionDocumental: > 0 } anterior
            || plan.GabineteDestino is null || plan.InventarioDestino is null || anterior.Gabinete is null || anterior.Inventario is null
            || !Regex.IsMatch(anterior.NombreGabinete, @"\A[A-Za-z_][A-Za-z0-9_]{0,63}\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100))
            || expedientes is null || auditoria is null || auditoria.IdOperacion == Guid.Empty || auditoria.UsuarioId <= 0
            || string.IsNullOrWhiteSpace(auditoria.LoginUsuario) || string.IsNullOrWhiteSpace(auditoria.Radicado)
            || auditoria.Contexto is not ("WORKFLOW" or "RADICACION") || auditoria.FechaOperacion == default
            || auditoria.IdTareaWorkflow < 0 || auditoria.IdRutaWorkflow < 0
            || (auditoria.Contexto == "WORKFLOW" && (auditoria.IdTareaWorkflow <= 0 || auditoria.IdRutaWorkflow <= 0))
            || (auditoria.Contexto == "RADICACION" && (auditoria.IdTareaWorkflow != 0 || auditoria.IdRutaWorkflow != 0))
            || conexion?.State != ConnectionState.Open || transaccion?.Connection != conexion
            || expedientes.Any(x => x is null || x.IdExpediente <= 0 || (x.AplicaXml && x.Indice is null) || (x.Indice is not null && (x.Indice.IdIndice <= 0
                || x.Indice.IdInventario != anterior.IdRegistroProduccionDocumental || x.Indice.IdExpediente != x.IdExpediente)))
            || expedientes.Select(x => x.IdExpediente).Distinct().Count() != expedientes.Count
            || (cambiaXml && !expedientes.Any(x => x.AplicaXml))) throw CrearFallo("TIPDOC-UPD-CONFIGURATION-INVALID");
        if (plan.Modo == ModoMutacionTipologiaDocumental.AplicarClasificacionRegla)
        {
            var destinoGabineteEsperado = anterior.GabineteIncluyeNombreArea ? plan.InventarioDestino : plan.InventarioDestino with { NombreArea = null };
            if (plan.IdRegla is not > 0 || plan.GabineteDestino != destinoGabineteEsperado
                || plan.GabineteDestino.IdArea is not > 0 || plan.GabineteDestino.IdSerie is not > 0
                || plan.GabineteDestino.IdTipologiaDocumental is not > 0 || string.IsNullOrWhiteSpace(plan.GabineteDestino.DescripcionTipologia))
                throw CrearFallo("TIPDOC-UPD-CONFIGURATION-INVALID");
        }
        else if (plan.Modo is ModoMutacionTipologiaDocumental.RetirarTipologia or ModoMutacionTipologiaDocumental.CambiarSoloTipologia)
        {
            if (anterior.Gabinete with { IdTipologiaDocumental = plan.GabineteDestino.IdTipologiaDocumental, DescripcionTipologia = plan.GabineteDestino.DescripcionTipologia } != plan.GabineteDestino
                || anterior.Inventario with { IdTipologiaDocumental = plan.InventarioDestino.IdTipologiaDocumental, DescripcionTipologia = plan.InventarioDestino.DescripcionTipologia } != plan.InventarioDestino
                || (plan.Modo == ModoMutacionTipologiaDocumental.RetirarTipologia && (plan.GabineteDestino.IdTipologiaDocumental is not null
                    || plan.GabineteDestino.DescripcionTipologia is not null || plan.InventarioDestino.IdTipologiaDocumental is not null || plan.InventarioDestino.DescripcionTipologia is not null))
                || (plan.Modo == ModoMutacionTipologiaDocumental.CambiarSoloTipologia && (plan.GabineteDestino.IdTipologiaDocumental is not > 0
                    || plan.GabineteDestino.IdTipologiaDocumental != plan.InventarioDestino.IdTipologiaDocumental
                    || string.IsNullOrWhiteSpace(plan.GabineteDestino.DescripcionTipologia) || plan.GabineteDestino.DescripcionTipologia != plan.InventarioDestino.DescripcionTipologia)))
                throw CrearFallo("TIPDOC-UPD-CONFIGURATION-INVALID");
        }
        else throw CrearFallo("TIPDOC-UPD-CONFIGURATION-INVALID");
    }

    /// <summary>Contrasta ambas representaciones actuales con el estado esperado usando el lector existente y los mismos bloqueos.</summary>
    /// <param name="identidad">Identidades del plan.</param>
    /// <param name="gabinete">Valores esperados en gabinete.</param>
    /// <param name="inventario">Valores esperados en inventario.</param>
    /// <param name="radicado">Radicado autorizado.</param>
    /// <param name="conexion">Conexión recibida.</param>
    /// <param name="transaccion">Transacción recibida.</param>
    /// <param name="cancelacion">Cancelación propagada.</param>
    /// <returns>Tarea completada si la identidad y todos los valores coinciden exactamente.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">La representación cambió o no puede acreditarse.</exception>
    private async Task ComprobarEstadoDocumentoAsync(EstadoDocumentoActualizacionTipologia identidad,
        ClasificacionActualizacionTipologia gabinete, ClasificacionActualizacionTipologia inventario, string radicado,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        var actual = await _documentos.ResolverDocumentoInventarioAsync(identidad.NombreGabinete, identidad.IdDocumento,
            radicado, conexion, transaccion, cancelacion).ConfigureAwait(false);
        if (actual.Inventario.IdRegistroProduccionDocumental != identidad.IdRegistroProduccionDocumental
            || actual.Columnas.ContainsKey("NOMBREAREA") != identidad.GabineteIncluyeNombreArea
            || ProyectarClasificacion(actual.Documento) != gabinete || ProyectarClasificacion(actual.Inventario) != inventario)
            throw CrearFallo("TIPDOC-UPD-CONCURRENT-CHANGE");
    }

    /// <summary>Proyecta sin normalizar los ocho valores que pueden participar en el cambio.</summary>
    /// <param name="fila">Fila real de gabinete o inventario.</param>
    /// <returns>Valores comparables que conservan null, mayúsculas y espacios.</returns>
    private static ClasificacionActualizacionTipologia ProyectarClasificacion(ClasificacionPersistidaTipologiaRow fila) => new()
    {
        IdArea = fila.IdArea, NombreArea = fila.NombreArea, IdSerie = fila.IdSerie, NombreSerie = fila.NombreSerie,
        IdSubSerie = fila.IdSubSerie, NombreSubSerie = fila.NombreSubSerie,
        IdTipologiaDocumental = fila.IdTipologiaDocumental, DescripcionTipologia = fila.DescripcionTipologia
    };

    /// <summary>Relee todos los índices del inventario, detectando altas, bajas o valores distintos al conjunto acreditado.</summary>
    /// <param name="esperados">Conjunto completo esperado.</param>
    /// <param name="idInventario">Identidad de inventario.</param>
    /// <param name="conexion">Conexión recibida.</param>
    /// <param name="transaccion">Transacción recibida.</param>
    /// <param name="cancelacion">Cancelación comprobada.</param>
    /// <returns>Tarea completada solo con coincidencia del conjunto y de los textos.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Índices distintos, ambiguos o lectura fallida.</exception>
    private async Task ComprobarIndicesAsync(IReadOnlyList<IndiceExpedienteTipologiaRow> esperados, long idInventario,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        var actuales = await ConsultarFilasAsync<IndiceExpedienteTipologiaRow>(new()
        {
            TableName = "ra_cert_indice_expediente",
            RawSelect = "id_cert_indice_expediente AS IdIndice, registro_producion_documental_ID_REGISTRO_PRODUCION_DOCUMENTAL AS IdInventario, expediente_archivo_ID_EXPEDIENTE AS IdExpediente, Tipologia_documental AS TipologiaDocumental",
            Filters = new() { ["registro_producion_documental_ID_REGISTRO_PRODUCION_DOCUMENTAL"] = idInventario }
        }, conexion, transaccion, true, cancelacion).ConfigureAwait(false);
        if (actuales.Count != esperados.Count || actuales.Select(x => x.IdIndice).Distinct().Count() != actuales.Count
            || esperados.Any(x => !actuales.Any(y => y.IdIndice == x.IdIndice && y.IdInventario == x.IdInventario
                && y.IdExpediente == x.IdExpediente && string.Equals(y.TipologiaDocumental, x.TipologiaDocumental, StringComparison.Ordinal))))
            throw CrearFallo("TIPDOC-UPD-CONCURRENT-CHANGE");
    }

    /// <summary>Traduce solo las columnas autorizadas por la variante funcional a nombres físicos existentes.</summary>
    /// <param name="valor">Clasificación destino acreditada.</param>
    /// <param name="inventario">Selecciona los nombres del inventario o del gabinete.</param>
    /// <param name="modo">Determina si pueden escribirse los seis campos de clasificación.</param>
    /// <param name="incluirNombreArea">Metadato físico del gabinete; el inventario siempre conserva su columna de nombre de área.</param>
    /// <returns>Dos columnas de tipología o clasificación existente completa, omitiendo NOMBREAREA cuando el gabinete no la almacena.</returns>
    private static Dictionary<string, object> CrearValoresClasificacion(ClasificacionActualizacionTipologia valor, bool inventario, ModoMutacionTipologiaDocumental modo, bool incluirNombreArea = true)
    {
        var valores = new Dictionary<string, object>
        {
            [inventario ? "ID_TIPO_DOCUMENTO" : "ID_TIPODOCUMENTO"] = valor.IdTipologiaDocumental!,
            [inventario ? "DESCRIPCION_TIPO_DOCUMENTO" : "TIPODOCUMENTO"] = valor.DescripcionTipologia!
        };
        if (modo != ModoMutacionTipologiaDocumental.AplicarClasificacionRegla) return valores;
        valores[inventario ? "ID_AREA_DEPARTAMENTO" : "ID_AREA"] = valor.IdArea!;
        if (inventario || incluirNombreArea) valores[inventario ? "NOMBRE_AREA_DEPARTAMENTO" : "NOMBREAREA"] = valor.NombreArea!;
        valores[inventario ? "ID_SERIE_DOCUMENTO" : "ID_SERIE"] = valor.IdSerie!;
        valores[inventario ? "SERIE_DOCUMENTO" : "NOMBRESERIE"] = valor.NombreSerie!;
        valores[inventario ? "ID_SUBSERIE_DOCUMENTO" : "ID_SUB_SERIE"] = valor.IdSubSerie!;
        valores[inventario ? "SUBSERIE_DOCUMENTO" : "NOMBRESUBSERIE"] = valor.NombreSubSerie!;
        return valores;
    }

    /// <summary>Exige tabla transaccional y valores representables antes de ejecutar una mutación.</summary>
    /// <param name="tabla">Tabla fija o gabinete validado.</param>
    /// <param name="valores">Columnas y valores preparados por servidor.</param>
    /// <param name="conexion">Conexión recibida.</param>
    /// <param name="transaccion">Transacción recibida.</param>
    /// <param name="cancelacion">Cancelación comprobada.</param>
    /// <returns>Tarea completada si todos los valores caben sin coerción ni truncado.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Motor, columna, tipo, nullabilidad o longitud incompatible.</exception>
    private async Task ValidarEscrituraFisicaAsync(string tabla, Dictionary<string, object> valores,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        var motores = await ConsultarFilasAsync<MotorTablaTipologiaRow>(new()
        {
            TableName = "information_schema.TABLES", RawSelect = "ENGINE AS Motor",
            Filters = new() { ["TABLE_NAME"] = tabla }, RawConditions = ["AND TABLE_SCHEMA = DATABASE()"]
        }, conexion, transaccion, false, cancelacion).ConfigureAwait(false);
        if (motores.Count != 1 || !string.Equals(motores[0].Motor, "InnoDB", StringComparison.OrdinalIgnoreCase))
            throw CrearFallo("TIPDOC-UPD-CONFIGURATION-INVALID");
        var columnas = await ConsultarFilasAsync<ColumnaEscrituraTipologiaRow>(new()
        {
            TableName = "information_schema.COLUMNS", RawSelect = "COLUMN_NAME AS Nombre, DATA_TYPE AS Tipo, COLUMN_TYPE AS TipoCompleto, IS_NULLABLE AS AdmiteNull, CHARACTER_MAXIMUM_LENGTH AS LongitudMaxima, CHARACTER_OCTET_LENGTH AS BytesMaximos",
            Filters = new() { ["TABLE_NAME"] = tabla }, RawConditions = ["AND TABLE_SCHEMA = DATABASE()"]
        }, conexion, transaccion, false, cancelacion).ConfigureAwait(false);
        foreach (var (nombre, valor) in valores)
        {
            var candidatas = columnas.Where(x => string.Equals(x.Nombre, nombre, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (candidatas.Length != 1) throw CrearFallo("TIPDOC-UPD-CONFIGURATION-INVALID");
            ValidarValorColumna(candidatas[0], valor);
        }
    }

    /// <summary>Comprueba límites enteros, caracteres, bytes y null sin depender del modo SQL de la conexión.</summary>
    /// <param name="columna">Metadatos físicos actuales.</param>
    /// <param name="valor">Valor interno que se pretende persistir.</param>
    /// <exception cref="FalloActualizacionTipologiaException">Valor no representable con exactitud.</exception>
    private static void ValidarValorColumna(ColumnaEscrituraTipologiaRow columna, object? valor)
    {
        if (columna.AdmiteNull is not ("YES" or "NO")) throw CrearFallo("TIPDOC-UPD-CONFIGURATION-INVALID");
        if (valor is null)
        {
            if (columna.AdmiteNull != "YES") throw CrearFallo("TIPDOC-UPD-CONFIGURATION-INVALID");
            return;
        }
        var tipo = columna.Tipo?.ToLowerInvariant();
        if (valor is string texto)
        {
            if (tipo is not ("char" or "varchar" or "tinytext" or "text" or "mediumtext" or "longtext")
                || columna.LongitudMaxima is null || columna.BytesMaximos is null
                || texto.EnumerateRunes().LongCount() > columna.LongitudMaxima
                || Encoding.UTF8.GetByteCount(texto) > columna.BytesMaximos) throw CrearFallo("TIPDOC-UPD-CONFIGURATION-INVALID");
            return;
        }
        if (valor is DateTime fecha)
        {
            if (tipo is not ("date" or "datetime" or "timestamp") || fecha.Year < 1000)
                throw CrearFallo("TIPDOC-UPD-CONFIGURATION-INVALID");
            return;
        }
        var bits = tipo switch { "tinyint" => 8, "smallint" => 16, "mediumint" => 24, "int" or "integer" => 32, "bigint" => 64, _ => 0 };
        if (bits == 0 || valor is not (int or long) || columna.TipoCompleto is null) throw CrearFallo("TIPDOC-UPD-CONFIGURATION-INVALID");
        var numero = Convert.ToDecimal(valor, CultureInfo.InvariantCulture);
        var sinSigno = columna.TipoCompleto.Contains("unsigned", StringComparison.OrdinalIgnoreCase);
        var maximo = sinSigno ? (decimal)Math.Pow(2, bits) - 1 : bits == 64 ? long.MaxValue : (decimal)Math.Pow(2, bits - 1) - 1;
        var minimo = sinSigno ? 0 : bits == 64 ? long.MinValue : -(decimal)Math.Pow(2, bits - 1);
        if (numero < minimo || numero > maximo) throw CrearFallo("TIPDOC-UPD-CONFIGURATION-INVALID");
    }

    /// <summary>Actualiza una única identidad existente y rechaza resultados sin número de filas acreditado.</summary>
    /// <param name="tabla">Tabla fija o gabinete acreditado.</param>
    /// <param name="filtros">Identidad y vínculos acreditados.</param>
    /// <param name="valores">Delta exclusivo preparado por servidor.</param>
    /// <param name="conexion">Conexión recibida.</param>
    /// <param name="transaccion">Transacción recibida.</param>
    /// <param name="cancelacion">Cancelación propagada.</param>
    /// <returns>Tarea completada solo si una fila fue afectada.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Conflicto de filas o fallo del proveedor.</exception>
    private async Task ActualizarFilaExactaAsync(string tabla, Dictionary<string, object> filtros, Dictionary<string, object> valores,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        var resultado = await _escritura.UpdateExactBeginTransV2Async(new() { TableName = tabla, Filters = filtros, UpdateValues = valores },
            conexion, transaccion, cancelacion).ConfigureAwait(false);
        ComprobarResultadoMutacion(resultado);
        if (resultado.TotalRecords != 1 || resultado.Data.Take(2).ToArray() is not [true]) throw CrearFallo("TIPDOC-UPD-CONCURRENT-CHANGE");
        cancelacion.ThrowIfCancellationRequested();
    }

    /// <summary>Prepara un INSERT parametrizado compatible con el motor existente, sin reutilizar el writer de almacenamiento.</summary>
    /// <param name="tabla">Tabla de auditoría fija.</param>
    /// <param name="valores">Datos ya verificados contra metadatos.</param>
    /// <returns>Consulta de inserción con nombres fijos y parámetros separados.</returns>
    private static QueryOptions CrearInsercion(string tabla, Dictionary<string, object> valores) => new()
    {
        TableName = tabla, IdentityColumn = "id_tran", ReglasValidacionCampo = valores,
        CampoParameterRegla = valores.Keys.Select(nombre => new CampoParameterRegla { Nombre = nombre, CampoTipo = new() { Tipo = "object" } }).ToList()
    };

    /// <summary>Conserva la causa interna de resultados fallidos y rechaza Data indeterminado.</summary>
    /// <typeparam name="T">Tipo de resultado del motor.</typeparam>
    /// <param name="resultado">Resultado de la mutación.</param>
    /// <exception cref="FalloActualizacionTipologiaException">Resultado fallido o indeterminado.</exception>
    private static void ComprobarResultadoMutacion<T>(QueryResult<T> resultado)
    {
        if (!resultado.Success || resultado.Data is null)
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-PERSISTENCE-FAILED", "persistence", Operacion,
                resultado.Cause, resultado.ErrorMessage, resultado.Cause is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
    }

    /// <summary>Lee metadatos o índices sin abrir otra conexión y conserva fallos sin convertirlos en ausencia.</summary>
    /// <typeparam name="T">Proyección real de la consulta.</typeparam>
    /// <param name="consulta">Consulta fija parametrizada.</param>
    /// <param name="conexion">Conexión recibida.</param>
    /// <param name="transaccion">Transacción recibida.</param>
    /// <param name="bloquear">Solicita bloqueo solo en tablas de negocio.</param>
    /// <param name="cancelacion">Cancelación comprobada.</param>
    /// <returns>Filas acreditadas, incluida colección vacía cuando realmente no hay registros.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Consulta fallida o indeterminada.</exception>
    private async Task<IReadOnlyList<T>> ConsultarFilasAsync<T>(QueryOptions consulta, IDbConnection conexion,
        IDbTransaction transaccion, bool bloquear, CancellationToken cancelacion) where T : class
    {
        cancelacion.ThrowIfCancellationRequested();
        consulta.LockMode = bloquear ? QueryLockMode.ForUpdate : QueryLockMode.None;
        var resultado = await _lectura.GetAllBeginTransAsync<T>(consulta, conexion, transaccion, bloquear).ConfigureAwait(false);
        ComprobarResultadoMutacion(resultado);
        cancelacion.ThrowIfCancellationRequested();
        return resultado.Data.ToArray();
    }

    /// <summary>Crea un rechazo controlado sin contenido documental ni detalles del proveedor.</summary>
    /// <param name="codigo">Código fijo del catálogo de actualización.</param>
    /// <returns>Excepción funcional interna para el coordinador transaccional.</returns>
    private static FalloActualizacionTipologiaException CrearFallo(string codigo) => new(codigo, "persistence", Operacion);
}
