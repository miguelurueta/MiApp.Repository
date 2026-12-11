using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MiApp.Models.Models.Administracion.Seguridad.Rbac;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Administracion.Seguridad.Rbac;

/// <summary>Registra/reproduce comandos de las tres familias sobre la unidad común, sin crear sus endpoints.</summary>
public interface IRbacRegistroComandoRepository
{
    /// <summary>Reautoriza bajo exclusión, detecta replay/conflicto y confirma cambio y evento como una unidad.</summary>
    /// <param name="contexto">Actor/ámbito acreditados.</param>
    /// <param name="comando">Contrato interno validado de la familia.</param>
    /// <param name="requestId">Correlación del servidor actual.</param>
    /// <param name="aplicar">Repositorio colaborador que valida estado/delegabilidad y aplica el cambio usando la sesión prestada.</param>
    /// <param name="cancellationToken">Cancelación de la unidad.</param>
    /// <returns>Resultado durable o replay autorizado; una huella distinta produce conflicto.</returns>
    Task<RbacComandoConfirmado> AplicarOReproducirComandoRbacAuditadoAsync(RbacAdministracionContexto contexto, RbacComandoCompartido comando,
        string requestId, Func<RbacSesionRepositorio, Task<RbacResultadoComando>> aplicar, CancellationToken cancellationToken = default);
}

/// <summary>El cerrojo compartido serializa claves ausentes y autoridad; UNIQUE de DB conserva la última defensa.</summary>
/// <param name="unidad">Unidad existente del módulo.</param>
public sealed class RbacRegistroComandoRepository(IRbacUnidadTrabajo unidad) : IRbacRegistroComandoRepository
{
    private sealed class EventoExistente { public string Huella { get; set; } = ""; public string Resultado { get; set; } = ""; }
    private static readonly IReadOnlyDictionary<string,string> Capacidades = new Dictionary<string,string> {
        ["perfil:crear"]="ADM_RBAC_PERFIL_CREAR", ["perfil:editar"]="ADM_RBAC_PERFIL_EDITAR",
        ["perfil:activar"]="ADM_RBAC_PERFIL_ESTADO", ["perfil:desactivar"]="ADM_RBAC_PERFIL_ESTADO",
        ["usuario_perfil:asignar"]="ADM_RBAC_USUARIO_ASIGNAR", ["usuario_perfil:revocar"]="ADM_RBAC_USUARIO_REVOCAR",
        ["perfil_permiso:asignar"]="ADM_RBAC_ASIGNAR", ["perfil_permiso:revocar"]="ADM_RBAC_REVOCAR" };

    /// <summary>Conserva resultado del primer comando exitoso y nunca reejecuta una mutación por repetir la misma key.</summary>
    /// <param name="contexto">Actor y ámbito acreditados.</param>
    /// <param name="comando">Comando interno; el actor procede únicamente del contexto.</param>
    /// <param name="requestId">Correlación actual validada.</param>
    /// <param name="aplicar">Mutación que comprueba expectativa y delegabilidad bajo esta sesión.</param>
    /// <param name="cancellationToken">Cancelación cooperativa.</param>
    /// <returns>Resultado confirmado/reproducido; conserva estado de commit incierto ante fallo.</returns>
    public Task<RbacComandoConfirmado> AplicarOReproducirComandoRbacAuditadoAsync(RbacAdministracionContexto contexto, RbacComandoCompartido comando,
        string requestId, Func<RbacSesionRepositorio, Task<RbacResultadoComando>> aplicar, CancellationToken cancellationToken = default)
    {
        ValidarContratoComandoAdministrativoRbac(contexto, comando, requestId);
        var capacidad = Capacidades[comando.Familia + ":" + comando.Operacion];
        var huella = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
            Version=1, contexto.ActorId, contexto.EmpresaId, contexto.ModuloId, Comando=comando })));
        return unidad.EjecutarTrabajoRbacConAutorizacionVigenteAsync(contexto, capacidad, true, async sesion => {
            var existentes = await sesion.ConsultarFilasRbacEnTransaccionAsync<EventoExistente>(new QueryOptions {
                TableName="adm_rbac_gestion_evento", RawSelect="huella_solicitud AS Huella,resultado_json AS Resultado",
                Filters=new() { ["clave_idempotencia"]=comando.Clave.ToString("D") }, Limit=2
            },true).ConfigureAwait(false);
            if (existentes.Length > 0) {
                if (existentes.Length != 1 || !string.Equals(existentes[0].Huella,huella,StringComparison.Ordinal))
                    throw new RbacAdministracionException("RBAC_ESTADO_EN_CONFLICTO","idempotencia","comparar_huella");
                var previo=JsonSerializer.Deserialize<RbacResultadoComando>(existentes[0].Resultado)
                    ?? throw new RbacAdministracionException("RBAC_DEPENDENCIA_NO_DISPONIBLE","idempotencia","leer_resultado");
                return new RbacComandoConfirmado(previo,true);
            }
            var resultado=await aplicar(sesion).ConfigureAwait(false);
            if (resultado.EstadoAnterior != comando.EstadoEsperado)
                throw new RbacAdministracionException("RBAC_ESTADO_EN_CONFLICTO","concurrencia","comparar_expectativa");
            if (resultado.PerfilId==0 || resultado.EstadoHttp is not (200 or 201)
                || resultado.UsuariosAfectados<0
                || resultado.RequiereNuevoLogin!=(comando.HuellaImpactoEsperada is not null ? resultado.CambioAplicado && resultado.UsuariosAfectados>0 : resultado.CambioAplicado && (comando.Familia!="perfil" || comando.Operacion is "activar" or "desactivar"))
                || resultado.EstadoAnterior is not ("ausente" or "activo" or "inactivo")
                || resultado.EstadoActual is not ("ausente" or "activo" or "inactivo")
                || (comando.Familia=="perfil" && comando.Operacion=="crear") != (resultado.EstadoHttp==201)
                || (comando.Operacion is "activar" or "asignar" && resultado.EstadoActual!="activo")
                || (comando.Operacion=="crear" && resultado.EstadoActual!="inactivo")
                || (comando.Operacion=="desactivar" && resultado.EstadoActual!="inactivo")
                || (comando.Operacion=="editar" && resultado.EstadoActual!=resultado.EstadoAnterior)
                || (comando.Operacion=="revocar" && resultado.EstadoActual!=(resultado.EstadoAnterior=="ausente" ? "ausente" : "inactivo")))
                throw new RbacAdministracionException("RBAC_OPERACION_FALLIDA","auditoria","validar_resultado");
            await sesion.RegistrarEventoAuditoriaComandoRbacAsync(new Dictionary<string,object?> {
                ["clave_idempotencia"]=comando.Clave.ToString("D"), ["huella_solicitud"]=huella,
                ["familia"]=comando.Familia, ["operacion"]=comando.Operacion, ["id_perfil"]=resultado.PerfilId,
                ["perfil_codigo"]=comando.PerfilCodigo, ["permiso_codigo"]=comando.PermisoCodigo,
                ["id_destinatario"]=comando.DestinatarioId, ["id_actor"]=contexto.ActorId,
                ["estado_anterior"]=resultado.EstadoAnterior, ["estado_actual"]=resultado.EstadoActual,
                ["cambio_aplicado"]=resultado.CambioAplicado, ["motivo"]=comando.Motivo,
                ["request_id"]=requestId, ["fecha_utc"]=DateTime.UtcNow,
                ["resultado_json"]=JsonSerializer.Serialize(resultado), ["estado_http"]=resultado.EstadoHttp
            }).ConfigureAwait(false);
            return new RbacComandoConfirmado(resultado,false);
        },cancellationToken);
    }

    /// <summary>Rechaza formas ambiguas y autoridad reservada antes de abrir la unidad; la capacidad se comprueba dentro.</summary>
    /// <param name="contexto">Actor acreditado.</param>
    /// <param name="c">Comando canónico.</param>
    /// <param name="requestId">Correlación del servidor.</param>
    private static void ValidarContratoComandoAdministrativoRbac(RbacAdministracionContexto contexto, RbacComandoCompartido c, string requestId)
    {
        if (c.Clave==Guid.Empty || !Capacidades.ContainsKey(c.Familia+":"+c.Operacion)
            || !Regex.IsMatch(c.PerfilCodigo,@"\A[A-Z][A-Z0-9_]{0,79}\z")
            || string.IsNullOrWhiteSpace(c.Motivo) || c.Motivo.Length>250 || c.Motivo.Any(x=>x>255 || x=='\0')
            || c.EstadoEsperado is not ("ausente" or "activo" or "inactivo")
            || !Regex.IsMatch(requestId,@"\A[A-Za-z0-9_:\-\.]{1,64}\z")
            || (c.Familia=="usuario_perfil") != c.DestinatarioId.HasValue
            || (c.Familia=="perfil_permiso") != (c.PermisoCodigo is not null)
            || c.DestinatarioId==0
            || (c.Familia=="perfil" && c.Operacion=="crear" && c.EstadoEsperado!="ausente")
            || (c.Familia=="perfil" && c.Operacion!="crear" && c.EstadoEsperado=="ausente")
            || (c.Familia=="perfil" && c.Operacion is "crear" or "editar" && (string.IsNullOrWhiteSpace(c.Nombre) || c.Nombre.Length>120))
            || c.NombreEsperado?.Length>120
            || new[] {c.Nombre,c.Descripcion,c.NombreEsperado,c.DescripcionEsperada}.Any(x=>x is not null && (x.Length>250 || x.Any(ch=>ch>255 || ch=='\0'))))
            throw new RbacAdministracionException("RBAC_SOLICITUD_INVALIDA","validacion","validar_comando");
        if (c.PerfilCodigo=="ADMIN_SEGURIDAD_RBAC"
            || c.PermisoCodigo is not null && (!Regex.IsMatch(c.PermisoCodigo,@"\AADM_[A-Z0-9_]{1,116}\z") || c.PermisoCodigo.StartsWith("ADM_RBAC_",StringComparison.Ordinal))
            || c.Familia=="usuario_perfil" && c.Operacion=="asignar" && c.DestinatarioId==contexto.ActorId)
            throw new RbacAdministracionException("RBAC_DELEGACION_NO_PERMITIDA","delegacion","validar_comando");
    }
}
