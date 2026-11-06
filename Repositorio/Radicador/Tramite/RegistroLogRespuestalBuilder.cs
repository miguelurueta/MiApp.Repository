using MiApp.Models.Models.GestorDocumental.Common.Audit;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRegistroLogRespuestalBuilder
    {
        /// <summary>Conserva la firma histórica de auditoría para consumidores compilados con el contrato anterior.</summary>
        /// <param name="idRespuesta">Solicitud de respuesta que se audita.</param>
        /// <param name="idUsuarioRadicador">Radicador relacionado con el actor.</param>
        /// <param name="idUsuarioGestion">Actor Gestión autenticado.</param>
        /// <param name="ipUsuario">Origen de la operación de dominio.</param>
        /// <param name="moduloRegistro">Módulo técnico de auditoría.</param>
        /// <param name="userOper">Login autenticado de la operación.</param>
        /// <returns>Campos de auditoría preparados mediante el constructor descriptivo compatible.</returns>
        RegistroLogRespuestalBuildResult Build(int idRespuesta,int idUsuarioRadicador,int idUsuarioGestion,string ipUsuario,string moduloRegistro,string userOper);
        /// <summary>Conserva el contrato Build de consumidores existentes y delega en la construccion descriptiva del registro.</summary>
        /// <param name="idRespuesta">Identificador de la solicitud de respuesta ya insertada.</param>
        /// <param name="idUsuarioRadicador">Identificador radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor Gestion autenticado que origina la operacion.</param>
        /// <param name="ipUsuario">Direccion de origen de la operacion para auditoria de dominio.</param>
        /// <param name="moduloRegistro">Modulo de auditoria de Radicacion validado por el servidor.</param>
        /// <param name="userOper">Login del actor de la operacion de auditoria.</param>
        /// <param name="fechaOperativa">Instante local capturado por la orquestacion para esta misma alta.</param>
        /// <param name="consecutivoRadicado">Consecutivo que debe describir el registro de auditoria.</param>
        /// <param name="nombrePlantilla">Nombre validado de la tabla de la plantilla.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        RegistroLogRespuestalBuildResult Build(
            int idRespuesta,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            string ipUsuario,
            string moduloRegistro,
            string userOper,
            DateTime? fechaOperativa = null,
            string consecutivoRadicado = "",
            string nombrePlantilla = "");

        /// <summary>Construye la auditoria de dominio con operacion, identidad e instante compartido; conserva fecha y hora completas para los listados legacy.</summary>
        /// <param name="idRespuesta">Identificador de la solicitud de respuesta ya insertada.</param>
        /// <param name="idUsuarioRadicador">Identificador radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor Gestion autenticado que origina la operacion.</param>
        /// <param name="ipUsuario">Direccion de origen de la operacion para auditoria de dominio.</param>
        /// <param name="moduloRegistro">Modulo de auditoria de Radicacion validado por el servidor.</param>
        /// <param name="userOper">Login del actor de la operacion de auditoria.</param>
        /// <param name="fechaOperativa">Instante local capturado por la orquestacion para esta misma alta.</param>
        /// <param name="consecutivoRadicado">Consecutivo que debe describir el registro de auditoria.</param>
        /// <param name="nombrePlantilla">Nombre validado de la tabla de la plantilla.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        RegistroLogRespuestalBuildResult ConstruirAuditoriaInicialRespuesta(
            int idRespuesta,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            string ipUsuario,
            string moduloRegistro,
            string userOper,
            DateTime? fechaOperativa = null,
            string consecutivoRadicado = "",
            string nombrePlantilla = "");
    }

    public sealed class RegistroLogRespuestalBuilder : IRegistroLogRespuestalBuilder
    {
        /// <summary>Conserva la sobrecarga histórica de seis argumentos y delega la construcción de auditoría de dominio.</summary>
        /// <param name="idRespuesta">Solicitud de respuesta que se audita.</param>
        /// <param name="idUsuarioRadicador">Radicador relacionado con el actor.</param>
        /// <param name="idUsuarioGestion">Actor Gestión autenticado.</param>
        /// <param name="ipUsuario">Origen de la operación de dominio.</param>
        /// <param name="moduloRegistro">Módulo técnico de auditoría.</param>
        /// <param name="userOper">Login autenticado de la operación.</param>
        /// <returns>Campos de auditoría preparados mediante el constructor descriptivo compatible.</returns>
        public RegistroLogRespuestalBuildResult Build(int idRespuesta,int idUsuarioRadicador,int idUsuarioGestion,string ipUsuario,string moduloRegistro,string userOper)
            => ConstruirAuditoriaInicialRespuesta(idRespuesta,idUsuarioRadicador,idUsuarioGestion,ipUsuario,moduloRegistro,userOper);
        /// <summary>Conserva el contrato Build de consumidores existentes y delega en la construccion descriptiva del registro.</summary>
        /// <param name="idRespuesta">Identificador de la solicitud de respuesta ya insertada.</param>
        /// <param name="idUsuarioRadicador">Identificador radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor Gestion autenticado que origina la operacion.</param>
        /// <param name="ipUsuario">Direccion de origen de la operacion para auditoria de dominio.</param>
        /// <param name="moduloRegistro">Modulo de auditoria de Radicacion validado por el servidor.</param>
        /// <param name="userOper">Login del actor de la operacion de auditoria.</param>
        /// <param name="fechaOperativa">Instante local capturado por la orquestacion para esta misma alta.</param>
        /// <param name="consecutivoRadicado">Consecutivo que debe describir el registro de auditoria.</param>
        /// <param name="nombrePlantilla">Nombre validado de la tabla de la plantilla.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        public RegistroLogRespuestalBuildResult Build(
            int idRespuesta,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            string ipUsuario,
            string moduloRegistro,
            string userOper,
            DateTime? fechaOperativa = null,
            string consecutivoRadicado = "",
            string nombrePlantilla = "")
            => ConstruirAuditoriaInicialRespuesta(idRespuesta, idUsuarioRadicador, idUsuarioGestion, ipUsuario, moduloRegistro, userOper, fechaOperativa, consecutivoRadicado, nombrePlantilla);

        /// <summary>Construye la auditoria de dominio con operacion, identidad e instante compartido; conserva fecha y hora completas para los listados legacy.</summary>
        /// <param name="idRespuesta">Identificador de la solicitud de respuesta ya insertada.</param>
        /// <param name="idUsuarioRadicador">Identificador radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor Gestion autenticado que origina la operacion.</param>
        /// <param name="ipUsuario">Direccion de origen de la operacion para auditoria de dominio.</param>
        /// <param name="moduloRegistro">Modulo de auditoria de Radicacion validado por el servidor.</param>
        /// <param name="userOper">Login del actor de la operacion de auditoria.</param>
        /// <param name="fechaOperativa">Instante local capturado por la orquestacion para esta misma alta.</param>
        /// <param name="consecutivoRadicado">Consecutivo que debe describir el registro de auditoria.</param>
        /// <param name="nombrePlantilla">Nombre validado de la tabla de la plantilla.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        public RegistroLogRespuestalBuildResult ConstruirAuditoriaInicialRespuesta(
            int idRespuesta,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            string ipUsuario,
            string moduloRegistro,
            string userOper,
            DateTime? fechaOperativa = null,
            string consecutivoRadicado = "",
            string nombrePlantilla = "")
        {
            try
            {
                var now = fechaOperativa ?? DateTime.Now;
                var moduloOficial = ResolveModuloRadicacion(moduloRegistro);
                var campos = new List<RegistroLogRespuestalCampo>
                {
                    new(idRespuesta, "id_respuesta", "id_respuesta_radicado"),
                    new(idUsuarioGestion, "ID_USER"),
                    new(idUsuarioRadicador, "id_usuario", "id_usuario_responsable", "id_usuario_radicador"),
                    new(now, "DATE_TRANS", "date_trans"),
                    new(now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture), "HORA_REGISTRO", "hora_registro"),
                    new(ipUsuario, "IP_TRANS", "ip_trans", "ip_usuario"),
                    new(moduloOficial, "MODULO_REGISTRO", "modulo_registro"),
                    new(userOper, "USER_OPER", "user_oper", "usuario_oper"),
                    new("RADICA SOLICITUD DE RESPUESTA", "desc_op", "desc_operacion", "descripcion", "observacion"),
                    new($"RADICA SOLICITUD DE RESPUESTA DEL RADICADO ({consecutivoRadicado}) el día {now:yyyy-MM-dd HH:mm:ss} desde la plantilla de radicación ({nombrePlantilla})", "CAMPOS", "campos"),
                    new(now, "fecha_operacion", "fecha_registro"),
                    new(now.ToUniversalTime(), "fecha_operacion_utc")
                };

                return new RegistroLogRespuestalBuildResult(campos);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"RegistroLogRespuestalBuilder.Build fallo: {ex.Message}", ex);
            }
        }

        private static string ResolveModuloRadicacion(string? moduloRegistro)
        {
            if (string.IsNullOrWhiteSpace(moduloRegistro))
            {
                return AuditModuleCatalog.Radicacion;
            }

            if (!AuditModuleCatalog.TryNormalize(moduloRegistro, out var normalized) ||
                !string.Equals(normalized, AuditModuleCatalog.Radicacion, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"ModuloRegistro invalido para radicacion: {moduloRegistro.Trim()}");
            }

            return normalized;
        }
    }

    public sealed class RegistroLogRespuestalBuildResult
    {
        public RegistroLogRespuestalBuildResult(IReadOnlyList<RegistroLogRespuestalCampo> campos)
        {
            Campos = campos;
        }

        public IReadOnlyList<RegistroLogRespuestalCampo> Campos { get; }
    }

    public sealed class RegistroLogRespuestalCampo
    {
        public RegistroLogRespuestalCampo(object? valor, params string[] candidatos)
        {
            Valor = valor;
            Candidatos = candidatos
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim())
                .ToArray();
        }

        public object? Valor { get; }
        public IReadOnlyList<string> Candidatos { get; }
    }
}
