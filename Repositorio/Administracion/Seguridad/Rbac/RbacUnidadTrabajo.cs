using System.Data;
using System.Data.Common;
using MiApp.Models.Models.Administracion.Seguridad.Rbac;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Administracion.Seguridad.Rbac;

/// <summary>Unidad común de repositorios RBAC; autoridad, recurso y evento comparten conexión y transacción.</summary>
public interface IRbacUnidadTrabajo
{
    /// <summary>Reautoriza antes del trabajo; confirma una única unidad o conserva diagnóstico de rollback/commit.</summary>
    /// <typeparam name="T">Resultado del trabajo del repositorio.</typeparam>
    /// <param name="contexto">Ámbito acreditado por servidor.</param>
    /// <param name="capacidad">Capacidad reservada exigida por el caso de uso.</param>
    /// <param name="escritura">Exige exclusión del protocolo RBAC antes de comprobar autoridad.</param>
    /// <param name="trabajo">Operación del repositorio sobre recursos prestados.</param>
    /// <param name="cancellationToken">Cancelación previa a lecturas/confirmación.</param>
    /// <returns>Resultado confirmado, sin exponer conexión o diagnóstico a HTTP.</returns>
    Task<T> EjecutarTrabajoRbacConAutorizacionVigenteAsync<T>(RbacAdministracionContexto contexto, string capacidad, bool escritura,
        Func<RbacSesionRepositorio, Task<T>> trabajo, CancellationToken cancellationToken = default);
}

/// <summary>Reutiliza la fábrica, engine y diagnóstico existentes sin infraestructura de datos paralela.</summary>
/// <param name="conexiones">Fábrica existente con catálogo cerrado de alias.</param>
/// <param name="engine">Engine Dapper parametrizado con API transaccional.</param>
public sealed class RbacUnidadTrabajo(IDbConnectionFactory conexiones, IDapperCrudEngine engine) : IRbacUnidadTrabajo
{
    /// <summary>Abre un snapshot para consultas o toma el cerrojo común de escrituras antes de reautorizar.</summary>
    /// <typeparam name="T">Resultado interno del repositorio.</typeparam>
    /// <param name="contexto">Actor y ámbito acreditados.</param>
    /// <param name="capacidad">Código de autoridad exigido.</param>
    /// <param name="escritura">Indica si el trabajo modificará estado.</param>
    /// <param name="trabajo">Trabajo que no debe cerrar recursos prestados.</param>
    /// <param name="cancellationToken">Cancelación cooperativa.</param>
    /// <returns>Resultado confirmado o excepción que conserva causa primaria y secundaria.</returns>
    public async Task<T> EjecutarTrabajoRbacConAutorizacionVigenteAsync<T>(RbacAdministracionContexto contexto, string capacidad, bool escritura,
        Func<RbacSesionRepositorio, Task<T>> trabajo, CancellationToken cancellationToken = default)
    {
        if (contexto.ActorId == 0 || string.IsNullOrWhiteSpace(contexto.Alias)
            || !conexiones.GetAvailableAliases().Contains(contexto.Alias, StringComparer.OrdinalIgnoreCase)
            || !string.Equals(conexiones.ProviderBsd(), "mysql", StringComparison.OrdinalIgnoreCase))
            throw new RbacAdministracionException("RBAC_DEPENDENCIA_NO_DISPONIBLE", "ambito", "abrir_unidad");
        if (!capacidad.StartsWith("ADM_RBAC_", StringComparison.Ordinal)
            || !capacidad.All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_'))
            throw new RbacAdministracionException("RBAC_OPERACION_NO_AUTORIZADA", "autorizacion", "validar_capacidad");
        cancellationToken.ThrowIfCancellationRequested();
        IDbConnection? conexion = null;
        IDbTransaction? transaccion = null;
        var diagnostico = new DatabaseOperationDiagnostics();
        try
        {
            conexion = await conexiones.GetOpenConnectionAsync(contexto.Alias).ConfigureAwait(false);
            transaccion = conexion.BeginTransaction(IsolationLevel.RepeatableRead);
            var sesion = new RbacSesionRepositorio(contexto, engine, conexion, transaccion, cancellationToken, escritura);
            if (escritura)
            {
                var cerrojo = await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacValorNumerico>(new QueryOptions {
                    TableName = "adm_rbac_serializacion", RawSelect = "id AS Valor", Filters = new() { ["id"] = 1 }, Limit = 1
                }, true).ConfigureAwait(false);
                if (cerrojo.Length != 1)
                    throw new RbacAdministracionException("RBAC_DEPENDENCIA_NO_DISPONIBLE", "autorizacion", "bloquear_autoridad");
            }
            var autoridad = await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacValorNumerico>(new QueryOptions {
                TableName = "adm_usuario_perfil", RawSelect = "adm_permiso.id_permiso AS Valor",
                Joins = ["JOIN adm_perfil ON adm_perfil.id_perfil=adm_usuario_perfil.id_perfil",
                    "JOIN adm_perfil_permiso ON adm_perfil_permiso.id_perfil=adm_perfil.id_perfil",
                    "JOIN adm_permiso ON adm_permiso.id_permiso=adm_perfil_permiso.id_permiso",
                    "JOIN remit_dest_interno ON remit_dest_interno.id_Remit_Dest_Int=adm_usuario_perfil.id_Remit_Dest_Int"],
                RawConditions = ["WHERE adm_usuario_perfil.id_Remit_Dest_Int=@actor AND adm_usuario_perfil.activo=1 AND adm_perfil.activo=1 AND adm_perfil_permiso.activo=1 AND adm_permiso.activo=1 AND remit_dest_interno.Estado_Usuario=1 AND BINARY adm_permiso.codigo=BINARY @capacidad"],
                RawParameters = new() { ["actor"] = contexto.ActorId, ["capacidad"] = capacidad }, Limit = 1
            }, escritura).ConfigureAwait(false);
            if (autoridad.Length == 0)
                throw new RbacAdministracionException("RBAC_OPERACION_NO_AUTORIZADA", "autorizacion", "validar_capacidad");
            var resultado = await trabajo(sesion).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            diagnostico.AttemptCommit();
            transaccion.Commit();
            diagnostico.ConfirmCommit();
            return resultado;
        }
        catch (Exception primaria)
        {
            var causa = primaria is DbException || conexion is null || transaccion is null
                ? new RbacAdministracionException("RBAC_DEPENDENCIA_NO_DISPONIBLE", "persistencia", "abrir_unidad", primaria)
                : primaria;
            diagnostico.Capture("rbac.unidad", causa);
            if (transaccion is not null)
            {
                try { transaccion.Rollback(); }
                catch (Exception secundaria) { diagnostico.CaptureSecondary("rbac.rollback", secundaria); }
            }
            throw new DatabaseOperationDiagnosticException(diagnostico);
        }
        finally {
            try { transaccion?.Dispose(); } catch (Exception secundaria) { diagnostico.CaptureSecondary("rbac.dispose_transaccion", secundaria); }
            try { conexion?.Dispose(); } catch (Exception secundaria) { diagnostico.CaptureSecondary("rbac.dispose_conexion", secundaria); }
            diagnostico.ThrowIfFailed();
        }
    }
}

/// <summary>Recursos prestados exclusivamente a repositorios colaboradores; el propietario confirma/cierra.</summary>
/// <param name="contexto">Ámbito de la unidad.</param>
/// <param name="engine">Engine existente.</param>
/// <param name="conexion">Conexión prestada abierta.</param>
/// <param name="transaccion">Transacción prestada.</param>
/// <param name="cancellationToken">Cancelación de la unidad.</param>
/// <param name="permiteEscritura">Indica que la unidad adquirió el protocolo exclusivo de escritura.</param>
public sealed class RbacSesionRepositorio(RbacAdministracionContexto contexto, IDapperCrudEngine engine,
    IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancellationToken, bool permiteEscritura)
{
    public RbacAdministracionContexto Contexto => contexto;

    /// <summary>Persiste evento completo con el engine V2 dentro de la misma transacción del cambio.</summary>
    /// <param name="valores">Columnas/valores cerrados del registro de comandos, nunca del request.</param>
    /// <returns>Tarea que solo finaliza si el evento fue insertado exactamente una vez.</returns>
    public async Task RegistrarEventoAuditoriaComandoRbacAsync(Dictionary<string,object?> valores)
    {
        if (!permiteEscritura || engine is not IDapperCrudTransactionalEngine escritura)
            throw new RbacAdministracionException("RBAC_DEPENDENCIA_NO_DISPONIBLE","auditoria","insertar_evento");
        var resultado=await escritura.InsertLongBeginTransV2Async(new QueryOptions {
            TableName="adm_rbac_gestion_evento",DefaultAlias=contexto.Alias,IdentityColumn="id_evento",
            ReglasValidacionCampo=valores.ToDictionary(x=>x.Key,x=>x.Value!),EnableAudit=false,
            CampoParameterRegla=valores.Keys.Select(nombre=>new CampoParameterRegla {
                Nombre=nombre,CampoTipo=new CampoTipo { Tipo="object" }
            }).ToList()
        },conexion,transaccion,cancellationToken).ConfigureAwait(false);
        if (!resultado.Success) throw CrearExcepcionRbacDesdeResultadoMotor(resultado,"auditoria","insertar_evento");
    }

    /// <summary>Permite al repositorio colaborador actualizar únicamente relaciones/perfiles bajo la misma unidad autorizada.</summary>
    /// <param name="consulta">Tabla fija, filtros obligatorios y valores construidos por el repositorio del comando.</param>
    /// <returns>Indica si exactamente una fila fue actualizada; nunca confirma ni cierra recursos prestados.</returns>
    public async Task<bool> ActualizarCamposRecursoRbacEnTransaccionAsync(QueryOptions consulta)
    {
        if (!permiteEscritura || engine is not IDapperCrudTransactionalEngine escritura
            || consulta.TableName is not ("adm_perfil" or "adm_usuario_perfil" or "adm_perfil_permiso")
            || consulta.Filters.Count == 0)
            throw new RbacAdministracionException("RBAC_SOLICITUD_INVALIDA","persistencia","actualizar_filas");
        consulta.DefaultAlias=contexto.Alias; consulta.EnableAudit=false;
        var resultado=await escritura.UpdateExactBeginTransV2Async(consulta,conexion,transaccion,cancellationToken).ConfigureAwait(false);
        if (!resultado.Success) throw CrearExcepcionRbacDesdeResultadoMotor(resultado,"persistencia","actualizar_filas");
        return resultado.TotalRecords==1;
    }


    /// <summary>Inserta un perfil, membresía o concesión con el motor transaccional existente, sin confirmar recursos prestados.</summary>
    /// <param name="tabla">Tabla fija de recurso: adm_perfil, adm_usuario_perfil o adm_perfil_permiso.</param>
    /// <param name="valores">Columnas cerradas construidas por el repositorio, nunca por binding HTTP.</param>
    /// <returns>Tarea completada solo si se insertó exactamente una fila.</returns>
    public async Task InsertarRecursoGestionRbacEnTransaccionAsync(string tabla, Dictionary<string,object?> valores)
    {
        if(!permiteEscritura || engine is not IDapperCrudTransactionalEngine escritura || tabla is not ("adm_perfil" or "adm_usuario_perfil" or "adm_perfil_permiso"))
            throw new RbacAdministracionException("RBAC_SOLICITUD_INVALIDA","persistencia","insertar_recurso");
        var resultado=await escritura.InsertExactBeginTransV2Async(new QueryOptions {
            TableName=tabla,DefaultAlias=contexto.Alias,EnableAudit=false,
            ReglasValidacionCampo=valores.ToDictionary(x=>x.Key,x=>x.Value!),
            CampoParameterRegla=valores.Keys.Select(nombre=>new CampoParameterRegla {Nombre=nombre,CampoTipo=new CampoTipo {Tipo="object"}}).ToList()
        },conexion,transaccion,cancellationToken).ConfigureAwait(false);
        if(!resultado.Success)throw CrearExcepcionRbacDesdeResultadoMotor(resultado,"persistencia","insertar_recurso");
        if(resultado.TotalRecords!=1)throw new RbacAdministracionException("RBAC_OPERACION_FALLIDA","persistencia","validar_insercion");
    }

    /// <summary>Ejecuta una consulta construida en Repository y conserva causa incluso en resultado fallido sin excepción.</summary>
    /// <typeparam name="T">Modelo interno de proyección.</typeparam>
    /// <param name="consulta">Opciones cerradas por el repositorio; no proceden de HTTP.</param>
    /// <param name="bloquear">Añade FOR UPDATE bajo el protocolo de exclusión de escrituras.</param>
    /// <returns>Filas de la misma unidad o fallo controlado con causa interna.</returns>
    public async Task<T[]> ConsultarFilasRbacEnTransaccionAsync<T>(QueryOptions consulta, bool bloquear = false) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        consulta.DefaultAlias = contexto.Alias;
        consulta.EnableAudit = false;
        var resultado = await engine.GetAllBeginTransAsync<T>(consulta, conexion, transaccion, bloquear).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!resultado.Success)
            throw CrearExcepcionRbacDesdeResultadoMotor(resultado,"persistencia","consultar_filas");
        return resultado.Data.ToArray();
    }

    /// <summary>Conserva código, clasificación y detalle del resultado fallido internamente, incluso sin excepción original.</summary>
    /// <typeparam name="T">Tipo del resultado devuelto por el engine.</typeparam>
    /// <param name="resultado">Resultado fallido original, cuyo detalle nunca se serializa ni registra en crudo.</param>
    /// <param name="etapa">Etapa fija elegida por el repositorio.</param>
    /// <param name="operacion">Operación fija elegida por el repositorio.</param>
    /// <returns>Excepción controlada que conserva la causa y los datos diagnósticos disponibles sin reemplazarlos por un genérico.</returns>
    private static RbacAdministracionException CrearExcepcionRbacDesdeResultadoMotor<T>(QueryResult<T> resultado,string etapa,string operacion)
    {
        var fallo=new RbacAdministracionException("RBAC_DEPENDENCIA_NO_DISPONIBLE",etapa,operacion,resultado.Cause);
        fallo.Data["rbac.engine.error_code"]=resultado.ErrorCode;
        fallo.Data["rbac.engine.error_kind"]=(int)resultado.ErrorKind;
        fallo.Data["rbac.engine.error_message"]=resultado.ErrorMessage;
        return fallo;
    }
}

/// <summary>Proyección numérica interna para existencia, autoridad y conteo.</summary>
public sealed class RbacValorNumerico { public long Valor { get; set; } }
