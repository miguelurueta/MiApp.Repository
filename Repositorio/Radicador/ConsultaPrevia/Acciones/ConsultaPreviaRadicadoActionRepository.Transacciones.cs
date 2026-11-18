using System.Data;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using Dapper;
using MiApp.Models.Models.Radicacion.ConsultaPrevia;
using MiApp.Models.Models.Radicacion.ResolucionDocumental;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Acciones;

public sealed partial class ConsultaPreviaRadicadoActionRepository
{
    /// <summary>Previsualiza o confirma un anexo limitado a las identidades preparadas y a su expediente original.</summary>
    /// <param name="comando">Preparación interna acreditada por el servicio; no contiene SQL del cliente.</param>
    /// <param name="alias">Alias autenticado al que pertenecen ambas identidades.</param>
    /// <param name="cancelacion">Cancelación que se observa antes de confirmar y durante cada comando.</param>
    /// <returns>Resultado compatible; la confirmación sólo se devuelve después de commit y liberación correctos.</returns>
    private Task<ConsultaPreviaRadicadoRelacionResult> EjecutarAnexoDocumentalAsync(
        ConsultaPreviaRadicadoAnexarExpedienteCommand comando, string alias, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        return EjecutarConRecursosAccionAsync(alias, comando.Confirmar, cancelacion, async contexto =>
        {
            ValidarPreparacionAccion(comando.IdentidadOrigen, comando.IdentidadDestino, comando.AliasDa,
                alias, comando.RadicadoOrigen, comando.RadicadoDestino, contexto.Diagnostico);
            var extremos = await RevalidarExtremosAccionAsync(contexto, alias, comando.IdentidadOrigen!, comando.IdentidadDestino!);
            var origen = extremos[comando.IdentidadOrigen!.Consecutivo];
            var destino = extremos[comando.IdentidadDestino!.Consecutivo];
            if (origen.IdExpediente != comando.IdExpediente || comando.IdExpediente <= 0
                || !string.Equals(origen.CodigoExpediente, comando.CodigoExpediente, StringComparison.Ordinal))
                throw CrearRechazoIdentidadAccion(contexto.Diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
            var vinculos = await ConsultarVinculosExpedienteAccionAsync(contexto, destino.Radicado);
            if (!comando.Confirmar) return new()
            {
                Aplicado = false, RequiereConfirmacion = true, TotalRelaciones = vinculos.Length,
                IdExpediente = comando.IdExpediente, CodigoExpediente = comando.CodigoExpediente
            };

            await ValidarTablasAtomicasAccionAsync(contexto, [comando.IdentidadOrigen.Tabla, comando.IdentidadDestino.Tabla,
                "system_plantilla_radicado", "ra_registro_general_radicacion", "expediente_archivo", "ra_relacion_radicado_externo_expediente"]);
            var expedientes = await ConsultarFilasAccionAsync<long>(contexto, "consulta-previa-accion-expediente",
                "SELECT ID_EXPEDIENTE FROM expediente_archivo WHERE ID_EXPEDIENTE=@id LIMIT 2 FOR UPDATE", new { id = comando.IdExpediente });
            if (expedientes.Length != 1 || vinculos.Length > 1)
                throw CrearRechazoIdentidadAccion(contexto.Diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
            var longitud = await ConsultarFilasAccionAsync<long?>(contexto, "consulta-previa-accion-esquema",
                "SELECT CHARACTER_MAXIMUM_LENGTH FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='ra_relacion_radicado_externo_expediente' AND COLUMN_NAME='RadicadoExterno'", null);
            if (longitud.Length != 1 || longitud[0] is not > 0 || destino.Radicado.EnumerateRunes().LongCount() > longitud[0])
                throw CrearRechazoIdentidadAccion(contexto.Diagnostico, MotivoResolucionDocumental.EsquemaIncompatible);

            var parametros = new { idDocumento = destino.IdRadicado, idPlantilla = destino.IdPlantilla,
                radicado = destino.Radicado, idExpediente = comando.IdExpediente, codigoExpediente = comando.CodigoExpediente };
            var afectadas = await EscribirFilasAccionAsync(contexto, "consulta-previa-accion-actualizar-documento",
                $"UPDATE {DelimitarTablaAccion(comando.IdentidadDestino.Tabla)} SET id_Expediente=@idExpediente,Expediente=@codigoExpediente WHERE id_Radicado=@idDocumento AND System_Plantilla_Radicado_id_Plantilla=@idPlantilla AND Consecutivo_Rad=@radicado", parametros);
            ValidarFilasAccion(afectadas, 1, contexto.Diagnostico, permitirCero: true);
            var comprobado = await ProyectarDocumentoAccionAsync(contexto, comando.IdentidadDestino);
            if (comprobado.IdExpediente != comando.IdExpediente || comprobado.CodigoExpediente != comando.CodigoExpediente)
                throw CrearRechazoIdentidadAccion(contexto.Diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
            if (vinculos.Length == 0)
                ValidarFilasAccion(await EscribirFilasAccionAsync(contexto, "consulta-previa-accion-insertar-expediente",
                    "INSERT INTO ra_relacion_radicado_externo_expediente (expediente_archivo_ID_EXPEDIENTE,RadicadoExterno,fechaRegistro) VALUES (@idExpediente,@radicado,CURRENT_TIMESTAMP)", parametros), 1, contexto.Diagnostico);
            else
                ValidarFilasAccion(await EscribirFilasAccionAsync(contexto, "consulta-previa-accion-actualizar-expediente",
                    "UPDATE ra_relacion_radicado_externo_expediente SET expediente_archivo_ID_EXPEDIENTE=@idExpediente,fechaRegistro=CURRENT_TIMESTAMP WHERE id_relacion_radicado_externo_expediente=@idVinculo AND RadicadoExterno=@radicado",
                    new { idExpediente = comando.IdExpediente, radicado = destino.Radicado, idVinculo = vinculos[0].Id }), 1, contexto.Diagnostico, permitirCero: true);
            var finales = await ConsultarVinculosExpedienteAccionAsync(contexto, destino.Radicado);
            if (finales.Length != 1 || finales[0].IdExpediente != comando.IdExpediente)
                throw CrearRechazoIdentidadAccion(contexto.Diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
            return new() { Aplicado = true, TotalRelaciones = 1, IdExpediente = comando.IdExpediente, CodigoExpediente = comando.CodigoExpediente };
        });
    }

    /// <summary>Confirma o previsualiza relaciones completas, serializando el conjunto del hijo antes de comprobar duplicados.</summary>
    /// <param name="comando">Identidades preparadas, modo y familia de relación autorizados por servicio.</param>
    /// <param name="alias">Alias autenticado que debe coincidir con la preparación.</param>
    /// <param name="cancelacion">Cancelación de las consultas y escrituras, observada antes del commit.</param>
    /// <returns>Conteo del hijo completo y resultado compatible de agrega, duplicado o remplaza.</returns>
    private Task<ConsultaPreviaRadicadoRelacionResult> EjecutarRelacionDocumentalAsync(
        ConsultaPreviaRadicadoRelacionCommand comando, string alias, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        return EjecutarConRecursosAccionAsync(alias, comando.Confirmar, cancelacion, async contexto =>
        {
            ValidarPreparacionAccion(comando.IdentidadOrigen, comando.IdentidadDestino, comando.AliasDa,
                alias, comando.RadicadoOrigen, comando.RadicadoDestino, contexto.Diagnostico);
            if (comando.Modo is not ("agrega" or "remplaza") || comando.TipoRelacion is not ("relacionado" or "antecedente" or "respuesta" or "otro"))
                throw CrearRechazoIdentidadAccion(contexto.Diagnostico, MotivoResolucionDocumental.EntradaInvalida);
            await RevalidarExtremosAccionAsync(contexto, alias, comando.IdentidadOrigen!, comando.IdentidadDestino!);
            var tabla = comando.TipoRelacion == "respuesta" ? "ra_relacion_radicados_respuestas" : "ra_entr_relacion_radicados";
            var origen = comando.IdentidadOrigen!; var destino = comando.IdentidadDestino!;
            var parametros = CrearParametrosRelacionAccion(origen, destino);
            var actuales = await ConsultarRelacionesHijoAccionAsync(contexto, tabla, parametros);
            var duplicado = actuales.Any(f => f.IdPlantillaPadre == origen.IdPlantilla && f.IdDocumentoPadre == origen.IdDocumento && f.ConsecutivoPadre == origen.Consecutivo);
            if (!comando.Confirmar) return new() { Aplicado = false, RequiereConfirmacion = true, DuplicadoEvitado = duplicado, TotalRelaciones = actuales.Length };
            await ValidarTablasAtomicasAccionAsync(contexto, [origen.Tabla, destino.Tabla, "system_plantilla_radicado", "ra_registro_general_radicacion", tabla]);
            if (duplicado && comando.Modo == "agrega") return new() { DuplicadoEvitado = true, TotalRelaciones = actuales.Length };
            if (comando.Modo == "remplaza" && actuales.Length > 0)
            {
                var conservada = actuales.FirstOrDefault(f => f.IdPlantillaPadre == origen.IdPlantilla && f.IdDocumentoPadre == origen.IdDocumento && f.ConsecutivoPadre == origen.Consecutivo) ?? actuales[0];
                var eliminadas = actuales.Where(f => f.Id != conservada.Id).Select(f => f.Id).ToArray();
                if (eliminadas.Length > 0)
                    ValidarFilasAccion(await EscribirFilasAccionAsync(contexto, "consulta-previa-accion-consolidar-relaciones",
                        $"DELETE FROM {tabla} WHERE ID_RELACION IN @ids AND {FiltroHijoAccion}",
                        new { ids = eliminadas, idPlantillaHijo = destino.IdPlantilla, idDocumentoHijo = destino.IdDocumento, consecutivoHijo = destino.Consecutivo }), eliminadas.Length, contexto.Diagnostico);
                parametros.Add("idRelacion", conservada.Id);
                ValidarFilasAccion(await EscribirFilasAccionAsync(contexto, "consulta-previa-accion-remplazar-relacion",
                    $"UPDATE {tabla} SET ID_PLANTILLA_RADICACION_PADRE=@idPlantillaPadre,ID_RADICADO_PLANTILLA_PADRE=@idDocumentoPadre,ID_RADICADO_GENERAL_PADRE=@consecutivoPadre WHERE ID_RELACION=@idRelacion AND {FiltroHijoAccion}", parametros), 1, contexto.Diagnostico, permitirCero: true);
            }
            else
                ValidarFilasAccion(await EscribirFilasAccionAsync(contexto, "consulta-previa-accion-insertar-relacion",
                    $"INSERT INTO {tabla} (ID_PLANTILLA_RADICACION_PADRE,ID_RADICADO_PLANTILLA_PADRE,ID_RADICADO_GENERAL_PADRE,ID_PLANTILLA_RADICACION_HIJO,ID_RADICADO_PLANTILLA_HIJO,ID_RADICADO_GENERAL_HIJO) VALUES (@idPlantillaPadre,@idDocumentoPadre,@consecutivoPadre,@idPlantillaHijo,@idDocumentoHijo,@consecutivoHijo)", parametros), 1, contexto.Diagnostico);
            var finales = await ConsultarRelacionesHijoAccionAsync(contexto, tabla, parametros);
            var esperado = comando.Modo == "remplaza" ? 1 : actuales.Length + 1;
            if (finales.Length != esperado || finales.Count(f => f.IdPlantillaPadre == origen.IdPlantilla && f.IdDocumentoPadre == origen.IdDocumento && f.ConsecutivoPadre == origen.Consecutivo) != 1)
                throw CrearRechazoIdentidadAccion(contexto.Diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
            return new() { Aplicado = true, TotalRelaciones = finales.Length };
        });
    }

    /// <summary>Posee conexión y transacción, conservando causa principal, commit observado y errores secundarios de limpieza.</summary>
    /// <param name="alias">Alias autenticado para abrir una única conexión propia.</param>
    /// <param name="confirmar">Sólo verdadero crea transacción y permite escrituras.</param>
    /// <param name="cancelacion">Cancelación que impide confirmar trabajo parcial.</param>
    /// <param name="accion">Operación interna que recibe recursos prestados del coordinador.</param>
    /// <returns>Resultado tras liberar recursos; un commit incierto no se convierte en confirmación ni se reintenta.</returns>
    private async Task<ConsultaPreviaRadicadoRelacionResult> EjecutarConRecursosAccionAsync(string alias, bool confirmar,
        CancellationToken cancelacion, Func<ContextoPersistenciaAccion, Task<ConsultaPreviaRadicadoRelacionResult>> accion)
    {
        var diagnostico = new DatabaseOperationDiagnostics();
        IDbConnection? conexion = null; IDbTransaction? transaccion = null;
        ConsultaPreviaRadicadoRelacionResult? resultado = null; OperationCanceledException? cancelada = null;
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            if (_resolvedorDocumental is null) throw CrearRechazoIdentidadAccion(diagnostico, MotivoResolucionDocumental.ContextoInvalido);
            conexion = await _dbConnectionFactory.GetOpenConnectionAsync(alias);
            cancelacion.ThrowIfCancellationRequested();
            if (!_resolvedorDocumental.ValidarConexionContextoDocumental(alias, conexion))
                throw CrearRechazoIdentidadAccion(diagnostico, MotivoResolucionDocumental.ContextoInvalido);
            if (confirmar)
            {
                if (_dbConnectionFactory.ProviderBsd().ToLowerInvariant() is not ("mysql" or "mariadb"))
                    throw CrearRechazoIdentidadAccion(diagnostico, MotivoResolucionDocumental.EsquemaIncompatible);
                transaccion = conexion.BeginTransaction(IsolationLevel.Serializable);
            }
            resultado = await accion(new(conexion, transaccion, diagnostico, cancelacion));
            cancelacion.ThrowIfCancellationRequested();
            if (transaccion is not null)
            {
                diagnostico.AttemptCommit();
                try { transaccion.Commit(); diagnostico.ConfirmCommit(); }
                catch (Exception causa) { diagnostico.Capture("consulta-previa-accion-commit", causa); throw; }
            }
        }
        catch (OperationCanceledException causa) { diagnostico.Capture("consulta-previa-accion-cancelacion", causa); cancelada = causa; }
        catch (DatabaseOperationDiagnosticException causa)
        {
            if (!ReferenceEquals(causa.Diagnostic, diagnostico))
            {
                diagnostico.Capture(causa.Diagnostic.Operation, causa.Diagnostic.Cause);
                foreach (var secundaria in causa.Diagnostic.Secondary) diagnostico.CaptureSecondary(secundaria.Operation, secundaria.Cause);
            }
        }
        catch (Exception causa) { diagnostico.Capture("consulta-previa-accion-persistencia", causa); }
        finally
        {
            if (diagnostico.Failed && transaccion is not null && !diagnostico.CommitConfirmed)
                try { transaccion.Rollback(); } catch (Exception secundaria) { diagnostico.CaptureSecondary("consulta-previa-accion-rollback", secundaria); }
            try { transaccion?.Dispose(); } catch (Exception secundaria) { diagnostico.CaptureSecondary("consulta-previa-accion-dispose-transaccion", secundaria); }
            try { conexion?.Dispose(); } catch (Exception secundaria) { diagnostico.CaptureSecondary("consulta-previa-accion-dispose-conexion", secundaria); }
        }
        if (cancelada is not null)
        {
            cancelada.Data[typeof(DatabaseOperationDiagnostics)] = diagnostico;
            ExceptionDispatchInfo.Capture(cancelada).Throw();
        }
        diagnostico.ThrowIfFailed();
        return resultado ?? throw CrearRechazoIdentidadAccion(diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
    }

    /// <summary>Revalida ambos consecutivos sin filtros que oculten una nueva ambigüedad, en orden estable y con recursos comunes.</summary>
    /// <param name="contexto">Recursos propios del caso de uso; el resolvedor sólo los toma prestados.</param>
    /// <param name="alias">Contexto autenticado de las dos referencias.</param>
    /// <param name="origen">Identidad previamente acreditada que no se puede sustituir.</param>
    /// <param name="destino">Identidad previamente acreditada del destino.</param>
    /// <returns>Proyecciones actuales de ambas identidades, indexadas por consecutivo persistido.</returns>
    private async Task<Dictionary<string, ConsultaPreviaRadicadoRelacionRadicadoModel>> RevalidarExtremosAccionAsync(
        ContextoPersistenciaAccion contexto, string alias, IdentidadDocumentalRadicacion origen, IdentidadDocumentalRadicacion destino)
    {
        var resultado = new Dictionary<string, ConsultaPreviaRadicadoRelacionRadicadoModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var esperada in new[] { origen, destino }.OrderBy(i => i.Tabla, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.IdDocumento))
        {
            contexto.Cancelacion.ThrowIfCancellationRequested();
            var resuelta = await _resolvedorDocumental!.ConsultarIdentidadDocumentoRadicacionAsync(esperada.Consecutivo, alias,
                contexto.Diagnostico, conexion: contexto.Conexion, transaccion: contexto.Transaccion,
                bloquear: contexto.Transaccion is not null, cancellationToken: contexto.Cancelacion);
            contexto.Diagnostico.ThrowIfFailed();
            contexto.Cancelacion.ThrowIfCancellationRequested();
            if (!resuelta.EsCorrecto) throw CrearRechazoIdentidadAccion(contexto.Diagnostico, resuelta.Motivo);
            var actual = resuelta.Valor!;
            if (actual.IdPlantilla != esperada.IdPlantilla || actual.IdDocumento != esperada.IdDocumento || actual.Direccion != esperada.Direccion
                || !string.Equals(actual.Tabla, esperada.Tabla, StringComparison.OrdinalIgnoreCase) || actual.Consecutivo != esperada.Consecutivo)
                throw CrearRechazoIdentidadAccion(contexto.Diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
            resultado[esperada.Consecutivo] = await ProyectarDocumentoAccionAsync(contexto, actual);
        }
        return resultado;
    }

    /// <summary>Lee expediente y claves únicamente de la fila acreditada, con los mismos recursos de revalidación.</summary>
    /// <param name="contexto">Conexión y transacción actuales, sin adquirir otra conexión.</param>
    /// <param name="identidad">Tabla e identidad del resolvedor compartido.</param>
    /// <returns>Una fila exacta; ausencia, multiplicidad o contradicción fallan cerrado.</returns>
    private static async Task<ConsultaPreviaRadicadoRelacionRadicadoModel> ProyectarDocumentoAccionAsync(
        ContextoPersistenciaAccion contexto, IdentidadDocumentalRadicacion identidad)
    {
        var filas = await ConsultarFilasAccionAsync<ConsultaPreviaRadicadoRelacionRadicadoModel>(contexto, "consulta-previa-accion-proyeccion",
            $"SELECT 1 AS Found,id_Radicado AS IdRadicado,System_Plantilla_Radicado_id_Plantilla AS IdPlantilla,Consecutivo_Rad AS Radicado,NULLIF(id_Expediente,0) AS IdExpediente,Expediente AS CodigoExpediente,Tipo_radicado_plantilla AS TipoRadicadoPlantilla FROM {DelimitarTablaAccion(identidad.Tabla)} WHERE id_Radicado=@idDocumento AND System_Plantilla_Radicado_id_Plantilla=@idPlantilla AND Consecutivo_Rad=@radicado LIMIT 2",
            new { idDocumento = identidad.IdDocumento, idPlantilla = identidad.IdPlantilla, radicado = identidad.Consecutivo });
        if (filas.Length != 1 || filas[0].IdRadicado != identidad.IdDocumento || filas[0].IdPlantilla != identidad.IdPlantilla || filas[0].Radicado != identidad.Consecutivo)
            throw CrearRechazoIdentidadAccion(contexto.Diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
        if (string.IsNullOrEmpty(filas[0].CodigoExpediente) && filas[0].IdExpediente is > 0)
            filas[0].CodigoExpediente = filas[0].IdExpediente!.Value.ToString(CultureInfo.InvariantCulture);
        return filas[0];
    }

    /// <summary>Exige tablas transaccionales antes de modificar datos; no presupone rollback sobre motores sin esa garantía.</summary>
    /// <param name="contexto">Recursos de la confirmación actual.</param>
    /// <param name="tablas">Nombres constantes o acreditados, no recibidos por HTTP.</param>
    /// <returns>Tarea completada sólo si todas las tablas existen y usan InnoDB.</returns>
    private static async Task ValidarTablasAtomicasAccionAsync(ContextoPersistenciaAccion contexto, string[] tablas)
    {
        var esperadas = tablas.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (var tabla in esperadas) DelimitarTablaAccion(tabla);
        var filas = await ConsultarFilasAccionAsync<TablaAtomicaAccion>(contexto, "consulta-previa-accion-esquema",
            "SELECT TABLE_NAME AS Nombre,ENGINE AS Motor FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME IN @tablas", new { tablas = esperadas });
        if (filas.Length != esperadas.Length || filas.Any(f => !string.Equals(f.Motor, "InnoDB", StringComparison.OrdinalIgnoreCase)))
            throw CrearRechazoIdentidadAccion(contexto.Diagnostico, MotivoResolucionDocumental.EsquemaIncompatible);
    }

    /// <summary>Lee los vínculos externos del único consecutivo acreditado, bloqueándolos durante confirmación.</summary>
    /// <param name="contexto">Conexión de la operación y transacción opcional.</param>
    /// <param name="radicado">Consecutivo persistido y globalmente resuelto.</param>
    /// <returns>Vínculos observados con PK e ID de expediente; el llamador controla su cardinalidad.</returns>
    private static Task<VinculoExpedienteAccion[]> ConsultarVinculosExpedienteAccionAsync(ContextoPersistenciaAccion contexto, string radicado)
        => ConsultarFilasAccionAsync<VinculoExpedienteAccion>(contexto, "consulta-previa-accion-vinculos-expediente",
            "SELECT id_relacion_radicado_externo_expediente AS Id,expediente_archivo_ID_EXPEDIENTE AS IdExpediente FROM ra_relacion_radicado_externo_expediente WHERE RadicadoExterno=@radicado ORDER BY id_relacion_radicado_externo_expediente" + (contexto.Transaccion is null ? "" : " FOR UPDATE"), new { radicado });

    /// <summary>Consulta el conjunto completo del hijo identificado sin incluir vínculos ajenos que compartan sólo consecutivo.</summary>
    /// <param name="contexto">Recursos actuales y cancelación.</param>
    /// <param name="tabla">Una de las dos tablas constantes elegidas por tipo de relación.</param>
    /// <param name="parametros">Identidad completa del hijo y del padre solicitado.</param>
    /// <returns>Relaciones del hijo, ordenadas por PK y bloqueadas al confirmar.</returns>
    private static Task<VinculoRadicadosAccion[]> ConsultarRelacionesHijoAccionAsync(ContextoPersistenciaAccion contexto, string tabla, object parametros)
        => ConsultarFilasAccionAsync<VinculoRadicadosAccion>(contexto, "consulta-previa-accion-vinculos-radicados",
            $"SELECT ID_RELACION AS Id,ID_PLANTILLA_RADICACION_PADRE AS IdPlantillaPadre,ID_RADICADO_PLANTILLA_PADRE AS IdDocumentoPadre,ID_RADICADO_GENERAL_PADRE AS ConsecutivoPadre FROM {tabla} WHERE {FiltroHijoAccion} ORDER BY ID_RELACION" + (contexto.Transaccion is null ? "" : " FOR UPDATE"), parametros);

    /// <summary>Ejecuta una lectura cancelable y conserva la excepción disponible con su etapa controlada.</summary>
    /// <typeparam name="T">Proyección interna de la consulta constante.</typeparam>
    /// <param name="contexto">Recursos prestados a la etapa, que no se liberan aquí.</param>
    /// <param name="etapa">Identificador interno controlado de diagnóstico.</param>
    /// <param name="sql">Sentencia del código backend con valores parametrizados.</param>
    /// <param name="parametros">Valores de identidad y contexto, nunca registrados.</param>
    /// <returns>Filas materializadas dentro de la vida de los recursos actuales.</returns>
    private static async Task<T[]> ConsultarFilasAccionAsync<T>(ContextoPersistenciaAccion contexto, string etapa, string sql, object? parametros)
    {
        try { return (await contexto.Conexion.QueryAsync<T>(new CommandDefinition(sql, parametros, contexto.Transaccion, cancellationToken: contexto.Cancelacion))).ToArray(); }
        catch (OperationCanceledException) { throw; }
        catch (Exception causa) { contexto.Diagnostico.Capture(etapa, causa); throw new DatabaseOperationDiagnosticException(contexto.Diagnostico); }
    }

    /// <summary>Escribe sólo con transacción propietaria y conserva causa/etapa sin convertir texto SQL en error público.</summary>
    /// <param name="contexto">Conexión y transacción vigentes de una confirmación.</param>
    /// <param name="etapa">Nombre constante que identifica la escritura observada.</param>
    /// <param name="sql">Sentencia definida por backend con valores parametrizados.</param>
    /// <param name="parametros">Identidades y valores del comando acreditado.</param>
    /// <returns>Conteo real del proveedor para contrastar cardinalidad e idempotencia.</returns>
    private static async Task<int> EscribirFilasAccionAsync(ContextoPersistenciaAccion contexto, string etapa, string sql, object parametros)
    {
        if (contexto.Transaccion is null) throw CrearRechazoIdentidadAccion(contexto.Diagnostico, MotivoResolucionDocumental.ContextoInvalido);
        try { return await contexto.Conexion.ExecuteAsync(new CommandDefinition(sql, parametros, contexto.Transaccion, cancellationToken: contexto.Cancelacion)); }
        catch (OperationCanceledException) { throw; }
        catch (Exception causa) { contexto.Diagnostico.Capture(etapa, causa); throw new DatabaseOperationDiagnosticException(contexto.Diagnostico); }
    }

    /// <summary>Contrasta preparación y alias antes de utilizar identidades internas en una escritura o preview.</summary>
    /// <param name="origen">Origen preparado por el servicio.</param>
    /// <param name="destino">Destino preparado por el servicio.</param>
    /// <param name="aliasPreparado">Alias asociado a la preparación, no proporcionado por el cliente.</param>
    /// <param name="aliasActual">Alias autenticado del recorrido actual.</param>
    /// <param name="consecutivoOrigen">Consecutivo de origen del comando existente.</param>
    /// <param name="consecutivoDestino">Destino real del comando; no se habilita radicación temporal.</param>
    /// <param name="diagnostico">Portador de rechazos seguros y causa disponible.</param>
    private static void ValidarPreparacionAccion(IdentidadDocumentalRadicacion? origen, IdentidadDocumentalRadicacion? destino,
        string aliasPreparado, string aliasActual, string consecutivoOrigen, string? consecutivoDestino, DatabaseOperationDiagnostics diagnostico)
    {
        if (origen is null || destino is null || string.IsNullOrWhiteSpace(aliasPreparado) || !string.Equals(aliasPreparado, aliasActual, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(origen.Consecutivo, consecutivoOrigen, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(destino.Consecutivo, consecutivoDestino, StringComparison.OrdinalIgnoreCase))
            throw CrearRechazoIdentidadAccion(diagnostico, MotivoResolucionDocumental.ContextoInvalido);
    }

    /// <summary>Verifica cardinalidad de escritura; cero sólo se admite cuando el llamador contrasta el estado final.</summary>
    /// <param name="actuales">Filas informadas por el proveedor.</param>
    /// <param name="esperadas">Cardinalidad exacta de la operación acotada.</param>
    /// <param name="diagnostico">Captura de identidad inconsistente ante modificaciones inesperadas.</param>
    /// <param name="permitirCero">Permite un UPDATE idempotente que debe verificarse por lectura posterior.</param>
    private static void ValidarFilasAccion(int actuales, int esperadas, DatabaseOperationDiagnostics diagnostico, bool permitirCero = false)
    {
        if (actuales != esperadas && !(permitirCero && actuales == 0))
            throw CrearRechazoIdentidadAccion(diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
    }

    /// <summary>Delimita exclusivamente nombres simples acreditados por el resolvedor y la configuración backend.</summary>
    /// <param name="tabla">Identificador físico sin esquema, expresiones ni instrucciones del cliente.</param>
    /// <returns>Nombre MySQL delimitado o fallo técnico sin incluir la entrada.</returns>
    private static string DelimitarTablaAccion(string tabla)
        => Regex.IsMatch(tabla, "^[A-Za-z_][A-Za-z0-9_]{0,99}$", RegexOptions.CultureInvariant)
            ? "`" + tabla + "`" : throw new InvalidOperationException("Identificador documental no permitido.");

    /// <summary>Construye los seis valores persistidos de una relación sin omitir los IDs documentales.</summary>
    /// <param name="origen">Identidad acreditada del padre.</param>
    /// <param name="destino">Identidad acreditada del hijo.</param>
    /// <returns>Parámetros Dapper del padre y del hijo; no contiene nombres SQL.</returns>
    private static DynamicParameters CrearParametrosRelacionAccion(IdentidadDocumentalRadicacion origen, IdentidadDocumentalRadicacion destino)
        => new(new { idPlantillaPadre = origen.IdPlantilla, idDocumentoPadre = origen.IdDocumento, consecutivoPadre = origen.Consecutivo,
            idPlantillaHijo = destino.IdPlantilla, idDocumentoHijo = destino.IdDocumento, consecutivoHijo = destino.Consecutivo });

    private const string FiltroHijoAccion = "ID_PLANTILLA_RADICACION_HIJO=@idPlantillaHijo AND ID_RADICADO_PLANTILLA_HIJO=@idDocumentoHijo AND ID_RADICADO_GENERAL_HIJO=@consecutivoHijo";

    /// <summary>Recursos prestados de una operación; sólo el coordinador de la acción confirma o libera.</summary>
    /// <param name="Conexion">Conexión propia del caso de uso y alias acreditado.</param>
    /// <param name="Transaccion">Transacción de confirmación o nula en preview.</param>
    /// <param name="Diagnostico">Causa principal y fallos secundarios compartidos.</param>
    /// <param name="Cancelacion">Cancelación de todas las etapas nuevas.</param>
    private sealed record ContextoPersistenciaAccion(IDbConnection Conexion, IDbTransaction? Transaccion,
        DatabaseOperationDiagnostics Diagnostico, CancellationToken Cancelacion);
    private sealed class TablaAtomicaAccion { public string Nombre { get; set; } = ""; public string Motor { get; set; } = ""; }
    private sealed class VinculoExpedienteAccion { public long Id { get; set; } public long IdExpediente { get; set; } }
    private sealed class VinculoRadicadosAccion
    {
        public long Id { get; set; } public long IdPlantillaPadre { get; set; }
        public long IdDocumentoPadre { get; set; } public string ConsecutivoPadre { get; set; } = "";
    }
}
