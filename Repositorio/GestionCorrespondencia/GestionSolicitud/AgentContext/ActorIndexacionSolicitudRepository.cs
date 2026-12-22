using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
using MiApp.Models.Models.GestionCorrespondencia.GestionSolicitud.AgentContext;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionSolicitud.AgentContext;

/// <summary>Consulta las cuentas y relaciones actuales sin recuperar credenciales ni aceptar aliases retenidos como autoridad.</summary>
public interface IActorIndexacionSolicitudRepository
{
    /// <summary>Obtiene una identidad de Gestión/DocuArchi coherente con la empresa, módulo y base configurados.</summary>
    /// <param name="ambito">Ámbito y alias configurados por el servidor.</param>
    /// <param name="seguimiento">Identificadores mínimos retenidos tras la admisión autorizada.</param>
    /// <param name="cancelacion">Cancelación antes y después de cada consulta legacy.</param>
    /// <returns>Identidad consultada, con vigencia y permiso actuales, o null si ya no existe una relación coherente.</returns>
    Task<SolicitudActorIndexacion?> ConsultarActorVigenteAsync(StorageProcessingScope ambito, SolicitudSeguimientoIndexacion seguimiento, CancellationToken cancelacion = default);
}

/// <summary>Proyecta únicamente identidad, relaciones y flags actuales; no selecciona passwords, tokens ni perfiles completos.</summary>
/// <param name="motor">Motor Dapper común con parámetros y diagnóstico interno.</param>
public sealed class ActorIndexacionSolicitudRepository(IDapperCrudEngine motor) : IActorIndexacionSolicitudRepository
{
    private sealed class Modulo
    {
        public string Alias { get; set; } = "";
    }
    private sealed class CuentaGestion
    {
        public string Login { get; set; } = "";
        public int Estado { get; set; }
        public DateTime? Vence { get; set; }
        public int Radicador { get; set; }
        public int Workflow { get; set; }
        public string LoginDocumental { get; set; } = "";
        public string LoginWorkflow { get; set; } = "";
    }
    private sealed class CuentaRelacionada
    {
        public string Login { get; set; } = "";
        public int Gestion { get; set; }
        public string LoginGestion { get; set; } = "";
        public int Estado { get; set; }
    }
    private sealed class Perfil
    {
        public int GestionRespuesta { get; set; }
    }

    /// <summary>Contrasta módulo/empresa y relaciones bidireccionales de las cuentas sin registrar datos de identidad.</summary>
    /// <param name="ambito">Base documental canónica del servidor.</param>
    /// <param name="seguimiento">Actor y origen previamente admitidos, que no conceden permisos por sí mismos.</param>
    /// <param name="cancelacion">Cancelación de las consultas.</param>
    /// <returns>Cuenta actual o null; las consultas fallidas conservan la excepción interna.</returns>
    public async Task<SolicitudActorIndexacion?> ConsultarActorVigenteAsync(StorageProcessingScope ambito, SolicitudSeguimientoIndexacion seguimiento, CancellationToken cancelacion = default)
    {
        var modulo = await ConsultarFilaUnicaAsync<Modulo>(new() { TableName = "gestor_modulos",
            RawSelect = "defaultDbAlias AS Alias", Filters = new() { ["ID_MODULO"] = seguimiento.Modulo,
                ["EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA"] = seguimiento.Empresa, ["ESTADO_MODULO"] = 1, ["TIPO_MODULO"] = "GESTOR DOCUMENTAL" } }, cancelacion);
        if (modulo is null || !string.Equals(modulo.Alias?.Trim(), ambito.Alias, StringComparison.OrdinalIgnoreCase)) return null;
        var cuenta = await ConsultarFilaUnicaAsync<CuentaGestion>(new() { TableName = "remit_dest_interno", DefaultAlias = ambito.Alias,
            RawSelect = "Login_Usuario AS Login,Estado_Usuario AS Estado,Fecha_Limite_Acceso AS Vence,Relacion_Id_Usuario_Radicacion AS Radicador,Relacion_Workflow AS Workflow,Relacion_Da_Login AS LoginDocumental,Relacion_Workflow_Login AS LoginWorkflow",
            Filters = new() { ["Id_Remit_Dest_Int"] = seguimiento.UsuarioGestion, ["Relacion_Da"] = seguimiento.UsuarioDocumental,
                ["Empresa_Gestion_Documental_Id_Empresa"] = seguimiento.Empresa } }, cancelacion);
        if (cuenta is null || string.IsNullOrWhiteSpace(cuenta.Login)) return null;
        var documental = await ConsultarFilaUnicaAsync<CuentaRelacionada>(new() { TableName = "usuarios_da", DefaultAlias = ambito.Alias,
            RawSelect = "idusuario AS Login,Relacion_Gestion AS Gestion,Relacion_Gestion_Login AS LoginGestion,EstadoUsuario AS Estado",
            Filters = new() { ["Clave_Usuario"] = seguimiento.UsuarioDocumental } }, cancelacion);
        if (documental is null || documental.Gestion != seguimiento.UsuarioGestion || documental.LoginGestion != cuenta.Login
            || documental.Login != cuenta.LoginDocumental) return null;
        var workflow = await ConsultarFilaUnicaAsync<Modulo>(new() { TableName = "gestor_modulos",
            RawSelect = "defaultDbAlias AS Alias", Filters = new() { ["WF_DEFAULT_GESTOR"] = seguimiento.Modulo,
                ["EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA"] = seguimiento.Empresa, ["ESTADO_MODULO"] = 1, ["TIPO_MODULO"] = "WORKFLOW DOCUMENTAL" } }, cancelacion);
        var vigente = cuenta.Estado == 1 && documental.Estado == 1
            && (!cuenta.Vence.HasValue || cuenta.Vence.Value.Date >= DateTime.Now.Date);
        if (seguimiento.Origen == "WORKFLOW" || seguimiento.TareaWorkflow.HasValue)
        {
            if (workflow is null || cuenta.Workflow <= 0) return null;
            var usuarioWorkflow = await ConsultarFilaUnicaAsync<CuentaRelacionada>(new() { TableName = "usuario_workflow", DefaultAlias = workflow.Alias,
                RawSelect = "login_Usuario AS Login,Relacion_Gestion AS Gestion,Relacion_Gestion_Login AS LoginGestion,ESTADO_USUARIO AS Estado",
                Filters = new() { ["idU_suario"] = cuenta.Workflow } }, cancelacion);
            if (usuarioWorkflow is null || usuarioWorkflow.Gestion != seguimiento.UsuarioGestion || usuarioWorkflow.LoginGestion != cuenta.Login
                || usuarioWorkflow.Login != cuenta.LoginWorkflow) return null;
            // El actor opera desde Gesti?n. La autorizaci?n Workflow se reeval?a por el resolutor can?nico;
            // no se autentica un login directo en ese m?dulo ni se traslada su fecha de acceso a esta operaci?n.
            vigente &= usuarioWorkflow.Estado == 1;
        }
        var perfil = cuenta.Radicador <= 0 ? null : await ConsultarFilaUnicaAsync<Perfil>(new() { TableName = "perfilar_usuario_radicador", DefaultAlias = ambito.Alias,
            RawSelect = "Permiso_Gestion_Respuesta AS GestionRespuesta", Filters = new() { ["Usuario_Radicador_id_usuario"] = cuenta.Radicador } }, cancelacion);
        return new() { Login = cuenta.Login, AliasWorkflow = workflow?.Alias, Radicador = cuenta.Radicador,
            CuentaVigente = vigente, PermiteGestionRespuesta = perfil?.GestionRespuesta == 1 };
    }

    /// <summary>Materializa como máximo dos candidatos y distingue ausencia de un error de datos o persistencia.</summary>
    /// <typeparam name="T">Proyección fija sin credenciales.</typeparam>
    /// <param name="opciones">Tabla, selección y filtros definidos exclusivamente por este repositorio.</param>
    /// <param name="cancelacion">Cancelación antes y después del motor legacy.</param>
    /// <returns>Fila única, null por ausencia o rechazo controlado por ambigüedad.</returns>
    private async Task<T?> ConsultarFilaUnicaAsync<T>(QueryOptions opciones, CancellationToken cancelacion) where T : class
    {
        cancelacion.ThrowIfCancellationRequested();
        opciones.Limit = 2;
        var resultado = await motor.GetAllAsync<T>(opciones).ConfigureAwait(false);
        cancelacion.ThrowIfCancellationRequested();
        if (!resultado.Success || resultado.Data is null)
            throw new StorageProcessingException("SOLICITUD_INDEXACION_ACTOR_CONSULTA_FALLIDA", resultado.Cause);
        var filas = resultado.Data.ToArray();
        if (filas.Length > 1) throw new StorageProcessingException("SOLICITUD_INDEXACION_ACTOR_AMBIGUO");
        return filas.SingleOrDefault();
    }
}
