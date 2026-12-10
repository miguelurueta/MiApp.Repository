using MiApp.Models.Models.Administracion.Seguridad.Rbac;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Administracion.Seguridad.Rbac;

/// <summary>Persistencia específica de seis comandos sobre el soporte transaccional existente.</summary>
public interface IRbacGestionPerfilesRepository
{
    /// <summary>Lee el estado completo para revisar impacto, después de autorizar consulta y operación.</summary>
    /// <param name="contexto">Actor y ámbito acreditados.</param>
    /// <param name="comando">Operación/destino de la revisión, no se ejecuta una mutación.</param>
    /// <param name="capacidad">Capacidad fija de la operación elegida por el servicio.</param>
    /// <param name="revisar">Cálculo de negocio sobre el snapshot prestado.</param>
    /// <param name="cancellationToken">Cancelación cooperativa.</param>
    /// <returns>Detalle e impacto del mismo snapshot sin cambios de filas ni eventos.</returns>
    Task<RbacRevisionGestion> ConsultarRevisionImpactoGestionRbacAsync(RbacAdministracionContexto contexto,RbacComandoCompartido comando,string capacidad,
        Func<RbacEstadoGestion,RbacImpactoGestion> revisar,CancellationToken cancellationToken=default);

    /// <summary>Reautoriza y resuelve replay antes de validar expectativas y mutar un recurso.</summary>
    /// <param name="contexto">Ámbito acreditado.</param>
    /// <param name="comando">Intención validada y clave de idempotencia.</param>
    /// <param name="requestId">Correlación actual.</param>
    /// <param name="revisar">Guardas e impacto ejecutados solo para intención nueva.</param>
    /// <param name="cancellationToken">Cancelación de la unidad.</param>
    /// <returns>Resultado confirmado o histórico reproducido.</returns>
    Task<RbacComandoConfirmado> EjecutarGestionPerfilOAsignacionRbacAsync(RbacAdministracionContexto contexto,RbacComandoCompartido comando,string requestId,
        Func<RbacEstadoGestion,RbacImpactoGestion> revisar,CancellationToken cancellationToken=default);
}

/// <summary>Usa tablas y SQL fijos con QueryOptions; cada mutación y su evento comparten unidad.</summary>
/// <param name="unidad">Unidad autorizada existente.</param>
/// <param name="registro">Registro durable compartido de comandos.</param>
public sealed class RbacGestionPerfilesRepository(IRbacUnidadTrabajo unidad,IRbacRegistroComandoRepository registro) : IRbacGestionPerfilesRepository
{
    /// <summary>Exige también consulta vigente dentro de la misma unidad, sin revelar recursos antes de autorizar.</summary>
    /// <param name="contexto">Actor/ámbito.</param>
    /// <param name="comando">Destino y operación.</param>
    /// <param name="capacidad">Capacidad fija requerida por operación.</param>
    /// <param name="revisar">Cálculo sin SQL de la capa de servicios.</param>
    /// <param name="cancellationToken">Cancelación.</param>
    /// <returns>Detalle e impacto coherentes sin paginación ni DML.</returns>
    public Task<RbacRevisionGestion> ConsultarRevisionImpactoGestionRbacAsync(RbacAdministracionContexto contexto,RbacComandoCompartido comando,string capacidad,
        Func<RbacEstadoGestion,RbacImpactoGestion> revisar,CancellationToken cancellationToken=default)
        => unidad.EjecutarTrabajoRbacConAutorizacionVigenteAsync(contexto,capacidad,false,async sesion=> {
            var autoridad=await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacValorNumerico>(new QueryOptions {
                TableName="adm_usuario_perfil up",RawSelect="pe.id_permiso AS Valor",
                Joins=["JOIN adm_perfil p ON p.id_perfil=up.id_perfil","JOIN adm_perfil_permiso pp ON pp.id_perfil=p.id_perfil","JOIN adm_permiso pe ON pe.id_permiso=pp.id_permiso"],
                RawConditions=["WHERE up.id_Remit_Dest_Int=@actor AND up.activo=1 AND p.activo=1 AND pp.activo=1 AND pe.activo=1 AND BINARY pe.codigo=BINARY 'ADM_RBAC_CONSULTAR'"],
                RawParameters=new(){["actor"]=contexto.ActorId},Limit=1
            }).ConfigureAwait(false);
            if(autoridad.Length==0)throw new RbacAdministracionException("RBAC_OPERACION_NO_AUTORIZADA","autorizacion","revisar_impacto");
            var estado=await LeerEstadoCompletoGestionRbacAsync(sesion,comando,false).ConfigureAwait(false);
            return new RbacRevisionGestion {Estado=estado,Impacto=revisar(estado)};
        },cancellationToken);

    /// <summary>Resuelve replay antes del callback; distingue estado esperado de huella obsoletos y conserva su causa controlada sin mutar el recurso.</summary>
    /// <param name="contexto">Ámbito acreditado del actor.</param>
    /// <param name="comando">Contrato interno validado.</param>
    /// <param name="requestId">Correlación del servidor.</param>
    /// <param name="revisar">Reglas de negocio y cálculo de impacto.</param>
    /// <param name="cancellationToken">Cancelación.</param>
    /// <returns>Resultado atómico de comando o reproducción.</returns>
    public Task<RbacComandoConfirmado> EjecutarGestionPerfilOAsignacionRbacAsync(RbacAdministracionContexto contexto,RbacComandoCompartido comando,string requestId,
        Func<RbacEstadoGestion,RbacImpactoGestion> revisar,CancellationToken cancellationToken=default)
        => registro.AplicarOReproducirComandoRbacAuditadoAsync(contexto,comando,requestId,async sesion=> {
            if(comando.Familia=="perfil" && comando.Operacion=="crear")return await CrearPerfilVacioInactivoRbacAsync(sesion,comando).ConfigureAwait(false);
            var estado=await LeerEstadoCompletoGestionRbacAsync(sesion,comando,true).ConfigureAwait(false);
            var impacto=revisar(estado);
            if(impacto.EstadoAnterior!=comando.EstadoEsperado) {
                var conflicto=new RbacAdministracionException("RBAC_ESTADO_EN_CONFLICTO","concurrencia","comparar_revision");
                conflicto.Data["rbac.conflict.reason"]="estado_esperado";
                conflicto.Data["rbac.conflict.resource"]=comando.Familia;
                conflicto.Data["rbac.conflict.expected"]=comando.EstadoEsperado;
                conflicto.Data["rbac.conflict.actual"]=impacto.EstadoAnterior;
                throw conflicto;
            }
            if(comando.HuellaImpactoEsperada is not null && !string.Equals(impacto.HuellaImpacto,comando.HuellaImpactoEsperada,StringComparison.Ordinal)) {
                var conflicto=new RbacAdministracionException("RBAC_ESTADO_EN_CONFLICTO","concurrencia","comparar_revision");
                conflicto.Data["rbac.conflict.reason"]="huella_impacto";
                throw conflicto;
            }
            var perfil=estado.Perfiles.Single(p=>p.Codigo==comando.PerfilCodigo);
            var cambio=impacto.EstadoAnterior!=impacto.EstadoActual;
            if(comando.Operacion=="editar") {
                if(!string.Equals(perfil.Nombre,comando.NombreEsperado,StringComparison.Ordinal) || !string.Equals(perfil.Descripcion,comando.DescripcionEsperada,StringComparison.Ordinal))
                    throw new RbacAdministracionException("RBAC_ESTADO_EN_CONFLICTO","concurrencia","comparar_metadatos");
                cambio=!string.Equals(perfil.Nombre,comando.Nombre,StringComparison.Ordinal) || !string.Equals(perfil.Descripcion,comando.Descripcion,StringComparison.Ordinal);
            }
            if(cambio)await AplicarTransicionRecursoGestionRbacAsync(sesion,comando,perfil.Id,impacto.EstadoAnterior).ConfigureAwait(false);
            return new RbacResultadoComando {PerfilId=perfil.Id,CambioAplicado=cambio,EstadoAnterior=impacto.EstadoAnterior,EstadoActual=impacto.EstadoActual,
                UsuariosAfectados=impacto.UsuariosAfectados,RequiereNuevoLogin=cambio && impacto.RequiereNuevoLogin};
        },cancellationToken);

    /// <summary>Inserta un código ausente, comprobando también equivalencias de la collation única antes del DML.</summary>
    /// <param name="sesion">Unidad con exclusión de escritura adquirida.</param>
    /// <param name="comando">Creación validada.</param>
    /// <returns>Resultado 201 vacío/inactivo sin relaciones implícitas.</returns>
    private static async Task<RbacResultadoComando> CrearPerfilVacioInactivoRbacAsync(RbacSesionRepositorio sesion,RbacComandoCompartido comando)
    {
        var existentes=await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacValorNumerico>(new QueryOptions {
            TableName="adm_perfil",RawSelect="id_perfil AS Valor",Filters=new(){["codigo"]=comando.PerfilCodigo},Limit=2
        },true).ConfigureAwait(false);
        if(existentes.Length!=0)throw new RbacAdministracionException("RBAC_ESTADO_EN_CONFLICTO","concurrencia","crear_perfil");
        await sesion.InsertarRecursoGestionRbacEnTransaccionAsync("adm_perfil",new() {
            ["codigo"]=comando.PerfilCodigo,["nombre"]=comando.Nombre,["descripcion"]=comando.Descripcion,["activo"]=false,
            ["creado_en"]=DateTime.UtcNow,["creado_por"]=sesion.Contexto.ActorId
        }).ConfigureAwait(false);
        var creado=await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacValorNumerico>(new QueryOptions {
            TableName="adm_perfil",RawSelect="id_perfil AS Valor",Filters=new(){["codigo"]=comando.PerfilCodigo},Limit=1
        },true).ConfigureAwait(false);
        return new(){PerfilId=checked((uint)creado.Single().Valor),CambioAplicado=true,EstadoAnterior="ausente",EstadoActual="inactivo",EstadoHttp=201};
    }

    /// <summary>Escribe solo si el estado o los metadatos cambian; conserva autoría original al revocar y no fabrica ausencias.</summary>
    /// <param name="sesion">Sesión de la unidad del comando.</param>
    /// <param name="comando">Cambio acreditado.</param>
    /// <param name="perfilId">ID resuelto por el repositorio.</param>
    /// <param name="anterior">Estado actual de la relación, nunca el esperado del cliente.</param>
    /// <returns>Tarea completada si la única fila objetivo fue creada o actualizada.</returns>
    private static async Task AplicarTransicionRecursoGestionRbacAsync(RbacSesionRepositorio sesion,RbacComandoCompartido comando,uint perfilId,string anterior)
    {
        var ahora=DateTime.UtcNow;
        var valores=new Dictionary<string,object>();
        var filtros=new Dictionary<string,object>{["id_perfil"]=perfilId};
        var tabla="adm_perfil";
        if(comando.Familia=="usuario_perfil") {
            tabla="adm_usuario_perfil";filtros["id_Remit_Dest_Int"]=comando.DestinatarioId!.Value;
            valores["activo"]=comando.Operacion=="asignar";valores["motivo"]=comando.Motivo;
            if(comando.Operacion=="asignar") {
                valores["asignado_en"]=ahora;valores["asignado_por"]=sesion.Contexto.ActorId;
                valores["revocado_en"]=null!;valores["revocado_por"]=null!;
                if(anterior=="ausente") {
                    await sesion.InsertarRecursoGestionRbacEnTransaccionAsync(tabla,filtros.Concat(valores).ToDictionary(x=>x.Key,x=>(object?)x.Value)).ConfigureAwait(false);return;
                }
            } else {valores["revocado_en"]=ahora;valores["revocado_por"]=sesion.Contexto.ActorId;}
        } else {
            valores["actualizado_en"]=ahora;valores["actualizado_por"]=sesion.Contexto.ActorId;
            if(comando.Operacion=="editar") {valores["nombre"]=comando.Nombre!;valores["descripcion"]=comando.Descripcion!;}
            else valores["activo"]=comando.Operacion=="activar";
        }
        if(!await sesion.ActualizarCamposRecursoRbacEnTransaccionAsync(new(){TableName=tabla,Filters=filtros,UpdateValues=valores}).ConfigureAwait(false))
            throw new RbacAdministracionException("RBAC_ESTADO_EN_CONFLICTO","concurrencia","actualizar_recurso");
    }

    /// <summary>Lee datos relevantes completos con filtros fijos, sin N+1 ni límites derivados de la página HTTP.</summary>
    /// <param name="sesion">Unidad con autoridad comprobada y snapshot coherente.</param>
    /// <param name="comando">Destino cuyo impacto se revisa.</param>
    /// <param name="bloquear">Usa lecturas actuales bloqueantes bajo el cerrojo de comandos.</param>
    /// <returns>Perfiles, personas, membresías y vías alternativas relevantes para guardas y huella.</returns>
    private static async Task<RbacEstadoGestion> LeerEstadoCompletoGestionRbacAsync(RbacSesionRepositorio sesion,RbacComandoCompartido comando,bool bloquear)
    {
        const string personas="SELECT u.id_Remit_Dest_Int FROM remit_dest_interno u WHERE u.id_Remit_Dest_Int=@actor OR u.id_Remit_Dest_Int=@destinatario OR u.id_Remit_Dest_Int IN (SELECT m.id_Remit_Dest_Int FROM adm_usuario_perfil m JOIN adm_perfil p ON p.id_perfil=m.id_perfil WHERE BINARY p.codigo=BINARY @perfil)";
        const string perfiles="SELECT p.id_perfil FROM adm_perfil p WHERE BINARY p.codigo=BINARY @perfil OR p.id_perfil IN (SELECT m.id_perfil FROM adm_usuario_perfil m WHERE m.id_Remit_Dest_Int IN ("+personas+"))";
        var parametros=new Dictionary<string,object>{["actor"]=sesion.Contexto.ActorId,["destinatario"]=comando.DestinatarioId??0,["perfil"]=comando.PerfilCodigo};
        var p=await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacPerfilGestion>(new(){TableName="adm_perfil",RawSelect="id_perfil AS Id,codigo AS Codigo,nombre AS Nombre,descripcion AS Descripcion,activo AS Activo,creado_en AS CreadoEn,creado_por AS CreadoPor,actualizado_en AS ActualizadoEn,actualizado_por AS ActualizadoPor",RawConditions=["WHERE id_perfil IN ("+perfiles+")"],RawParameters=parametros},bloquear).ConfigureAwait(false);
        var u=await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacPersonaGestion>(new(){TableName="remit_dest_interno",RawSelect="id_Remit_Dest_Int AS Id,(Estado_Usuario=1) AS Activo",RawConditions=["WHERE id_Remit_Dest_Int IN ("+personas+")"],RawParameters=parametros},bloquear).ConfigureAwait(false);
        var m=await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacMembresiaGestion>(new(){TableName="adm_usuario_perfil",RawSelect="id_Remit_Dest_Int AS UsuarioId,id_perfil AS PerfilId,activo AS Activo,asignado_en AS AsignadoEn,asignado_por AS AsignadoPor,revocado_en AS RevocadoEn,revocado_por AS RevocadoPor",RawConditions=["WHERE id_Remit_Dest_Int IN ("+personas+")"],RawParameters=parametros},bloquear).ConfigureAwait(false);
        var c=await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacConcesionGestion>(new(){TableName="adm_perfil_permiso",RawSelect="id_perfil AS PerfilId,id_permiso AS PermisoId,activo AS Activo,asignado_en AS AsignadoEn,asignado_por AS AsignadoPor",RawConditions=["WHERE id_perfil IN ("+perfiles+")"],RawParameters=parametros},bloquear).ConfigureAwait(false);
        var pe=await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacPermisoGestion>(new(){TableName="adm_permiso",RawSelect="id_permiso AS Id,codigo AS Codigo,activo AS Activo",RawConditions=["WHERE id_permiso IN (SELECT c.id_permiso FROM adm_perfil_permiso c WHERE c.id_perfil IN ("+perfiles+"))"],RawParameters=parametros},bloquear).ConfigureAwait(false);
        return new(){Perfiles=p,Personas=u,Membresias=m,Concesiones=c,Permisos=pe};
    }
}
