using MiApp.DTOs.DTOs.Radicacion.Tramite;
using MiApp.Models.Models.Radicacion.TipoTramite;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRegistroRadicacionPolicyService
    {
        /// <summary>Resuelve qué escrituras requiere el alta: modalidad backend 3 excluye solicitud y auditoría de respuesta; conserva estado DA y registro PQR independientes.</summary>
        /// <param name="request">Solicitud compatible cuyo módulo solo actúa como respaldo histórico del estado DA cuando falta modalidad backend.</param>
        /// <param name="citaEstructuraTipoDoEntrante">Configuración backend del trámite; únicamente su modalidad 3 desactiva la solicitud aunque requiera respuesta.</param>
        /// <returns>Decisiones de solicitud/auditoría, estado DA y PQR; no modifica configuración ni crea registros.</returns>
        RegistroRadicacionDecision Evaluate(
            RegistrarRadicacionEntranteRequestDto request,
            TipoDocEntrante citaEstructuraTipoDoEntrante);
    }

    public sealed class RegistroRadicacionPolicyService : IRegistroRadicacionPolicyService
    {
        /// <summary>Resuelve qué escrituras requiere el alta: modalidad backend 3 excluye solicitud y auditoría de respuesta; conserva estado DA y registro PQR independientes.</summary>
        /// <param name="request">Solicitud compatible cuyo módulo solo actúa como respaldo histórico del estado DA cuando falta modalidad backend.</param>
        /// <param name="citaEstructuraTipoDoEntrante">Configuración backend del trámite; únicamente su modalidad 3 desactiva la solicitud aunque requiera respuesta.</param>
        /// <returns>Decisiones de solicitud/auditoría, estado DA y PQR; no modifica configuración ni crea registros.</returns>
        public RegistroRadicacionDecision Evaluate(
            RegistrarRadicacionEntranteRequestDto request,
            TipoDocEntrante citaEstructuraTipoDoEntrante)
        {
            var tipoModuloEnvio = citaEstructuraTipoDoEntrante?.util_tipo_modulo_envio > 0
                ? citaEstructuraTipoDoEntrante.util_tipo_modulo_envio
                : request?.tipoModuloRadicacion ?? 1;
            var ejecutaQ06Q07 = citaEstructuraTipoDoEntrante?.requiere_respuesta == 1
                && citaEstructuraTipoDoEntrante.util_tipo_modulo_envio != 3;
            var ejecutaQ08 = tipoModuloEnvio == 2
                || tipoModuloEnvio == 3;
            var ejecutaQ09 = string.Equals(
                request?.TipoRadicado?.TipoRadicacion,
                "PQR",
                StringComparison.OrdinalIgnoreCase);

            return new RegistroRadicacionDecision
            {
                EjecutaQ06Q07 = ejecutaQ06Q07,
                EjecutaQ08 = ejecutaQ08,
                EjecutaQ09 = ejecutaQ09
            };
        }
    }

    public sealed class RegistroRadicacionDecision
    {
        public bool EjecutaQ06Q07 { get; set; }
        public bool EjecutaQ08 { get; set; }
        public bool EjecutaQ09 { get; set; }
    }
}
