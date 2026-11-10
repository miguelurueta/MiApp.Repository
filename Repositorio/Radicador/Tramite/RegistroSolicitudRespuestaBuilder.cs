using MiApp.DTOs.DTOs.Radicacion.Tramite;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRegistroSolicitudRespuestaBuilder
    {
        /// <summary>Conserva el contrato Build de consumidores existentes y delega en la construccion descriptiva del registro.</summary>
        /// <param name="request">Solicitud documental canonica cuya informacion se convierte en campos persistidos.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion del tramite y fecha operativa resueltas en backend.</param>
        /// <param name="idUsuarioRadicador">Identificador radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor del alta conservado en la firma por compatibilidad; se audita en Q07 y no determina al propietario de respuesta.</param>
        /// <param name="idRadicadoPlantilla">Identificador persistido de la fila documental.</param>
        /// <param name="radicadoTexto">Consecutivo definitivo que vincula la solicitud de respuesta.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        RegistroSolicitudRespuestaBuildResult Build(
            RegistrarRadicacionEntranteRequestDto request,
            ParametrosRadicadosDto parametrosBackendResult,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            int idRadicadoPlantilla,
            string radicadoTexto);

        /// <summary>Construye la solicitud con el destinatario como responsable y propietario de respuesta, separado del actor de auditoría.</summary>
        /// <param name="request">Solicitud documental canonica cuya informacion se convierte en campos persistidos.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion del tramite y fecha operativa resueltas en backend.</param>
        /// <param name="idUsuarioRadicador">Identificador radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor del alta conservado en la firma por compatibilidad; se audita en Q07 y no determina al propietario de respuesta.</param>
        /// <param name="idRadicadoPlantilla">Identificador persistido de la fila documental.</param>
        /// <param name="radicadoTexto">Consecutivo definitivo que vincula la solicitud de respuesta.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        RegistroSolicitudRespuestaBuildResult ConstruirSolicitudRespuesta(
            RegistrarRadicacionEntranteRequestDto request,
            ParametrosRadicadosDto parametrosBackendResult,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            int idRadicadoPlantilla,
            string radicadoTexto);
    }

    public sealed class RegistroSolicitudRespuestaBuilder : IRegistroSolicitudRespuestaBuilder
    {
        /// <summary>Conserva el contrato Build de consumidores existentes y delega en la construccion descriptiva del registro.</summary>
        /// <param name="request">Solicitud documental canonica cuya informacion se convierte en campos persistidos.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion del tramite y fecha operativa resueltas en backend.</param>
        /// <param name="idUsuarioRadicador">Identificador radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor del alta conservado en la firma por compatibilidad; se audita en Q07 y no determina al propietario de respuesta.</param>
        /// <param name="idRadicadoPlantilla">Identificador persistido de la fila documental.</param>
        /// <param name="radicadoTexto">Consecutivo definitivo que vincula la solicitud de respuesta.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        public RegistroSolicitudRespuestaBuildResult Build(
            RegistrarRadicacionEntranteRequestDto request,
            ParametrosRadicadosDto parametrosBackendResult,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            int idRadicadoPlantilla,
            string radicadoTexto)
            => ConstruirSolicitudRespuesta(request, parametrosBackendResult, idUsuarioRadicador, idUsuarioGestion, idRadicadoPlantilla, radicadoTexto);

        /// <summary>Construye la solicitud con el destinatario como responsable y propietario de respuesta, separado del actor de auditoría.</summary>
        /// <param name="request">Solicitud documental canonica cuya informacion se convierte en campos persistidos.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion del tramite y fecha operativa resueltas en backend.</param>
        /// <param name="idUsuarioRadicador">Identificador radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor del alta conservado en la firma por compatibilidad; se audita en Q07 y no determina al propietario de respuesta.</param>
        /// <param name="idRadicadoPlantilla">Identificador persistido de la fila documental.</param>
        /// <param name="radicadoTexto">Consecutivo definitivo que vincula la solicitud de respuesta.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        public RegistroSolicitudRespuestaBuildResult ConstruirSolicitudRespuesta(
            RegistrarRadicacionEntranteRequestDto request,
            ParametrosRadicadosDto parametrosBackendResult,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            int idRadicadoPlantilla,
            string radicadoTexto)
        {
            try
            {
                var remitDestInternoId = GetRemitDestInternoId(request);
                var idAreaRemitDestInterno = ResolveIdAreaRemitDestInterno(request, parametrosBackendResult);
                var idTipoRadicado = request.TipoRadicado?.IdTipoRadicado > 0 ? request.TipoRadicado.IdTipoRadicado : 0;
                var tramiteDocumento = string.IsNullOrWhiteSpace(request.Tipo_tramite?.Descripcion)
                    ? parametrosBackendResult.TipoDocEntrante.DescripcionDoc
                    : request.Tipo_tramite.Descripcion.Trim();

                var campos = new List<RegistroSolicitudRespuestaCampo>
                {
                    new(request.IdPlantilla, "system_plantilla_radicado_id_plantilla", "System_Plantilla_Radicado_id_Plantilla", "id_plantilla"),
                    new(idRadicadoPlantilla, "id_radicado_plantilla", "id_radicado"),
                    new(radicadoTexto, "RADICADO", "radicado"),
                    new(request.Remitente?.Nombre?.Trim() ?? string.Empty, "DESTINATARIO", "destinatario"),
                    new(parametrosBackendResult.TipoDocEntrante.RequiereRespuesta, "TIPO_RESPUESTA_ELAB_USUARIO"),
                    new(tramiteDocumento, "TRAMITE_DOCUMENTO", "tramite_documento"),
                    new(remitDestInternoId, "id_usuario_gestion_propietario", "ID_USER"),
                    new(idUsuarioRadicador, "id_usuario_responsable", "id_usuario_radicador", "id_usuario"),
                    new(GetDestinatarioExternoId(request), "codigo_dest_externo"),
                    new(parametrosBackendResult.NombreAreaRemitdest.NombreArea, "AREA_RESPONSABLE", "area_responsable"),
                    new(parametrosBackendResult.NombreAreaRemitdest.CargoRemite, "CARGO_RESPONSABLE", "cargo_responsable"),
                    new(GetDestinatarioNombre(request, parametrosBackendResult), "USUARIO_RESPONSABLE", "usuario_responsable"),
                    new(idTipoRadicado, "IdtipoRadicado", "IdTipoRadicado"),
                    new(parametrosBackendResult.RemitDestInterno.Login_Usuario, "USER_OPER", "user_oper", "usuario_oper"),
                    new(request.ASUNTO, "asunto", "Asunto"),
                    new(request.TipoRadicado?.TipoRadicacion, "tipo_radicacion", "tipo_radicado", "TipoRadicado"),
                    new(remitDestInternoId, "ID_REMIT_DEST_INT", "id_remit_dest_int", "Remit_Dest_Interno_id_Remit_Dest_Int"),
                    new(idAreaRemitDestInterno, "ID_AREA", "id_area"),
                    new(ResolveFechaVence(request), "FECHA_VENCE", "fecha_vence"),
                    new(ValoresInternosAltaRadicacion.ObtenerFechaOperativa(parametrosBackendResult), "fecha_registro", "Fecha_Registro"),
                    new(ValoresInternosAltaRadicacion.ObtenerFechaOperativa(parametrosBackendResult).ToUniversalTime(), "fecha_registro_utc")
                };

                return new RegistroSolicitudRespuestaBuildResult(campos);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"RegistroSolicitudRespuestaBuilder.Build fallo: {ex.Message}", ex);
            }
        }

        private static string GetDestinatarioNombre(
            RegistrarRadicacionEntranteRequestDto request,
            ParametrosRadicadosDto? parametrosBackendResult = null)
        {
            var nombreBackend = parametrosBackendResult?.NombreAreaRemitdest?.NombreRemitente?.Trim();
            if (!string.IsNullOrWhiteSpace(nombreBackend))
            {
                return nombreBackend;
            }

            return request.Destinatario?.Destinatario?.Trim() ?? string.Empty;
        }

        private static long GetDestinatarioExternoId(RegistrarRadicacionEntranteRequestDto request)
        {
            if ((request.Remitente?.id_Dest_Ext ?? 0) > 0)
            {
                return request.Remitente!.id_Dest_Ext;
            }

            var campoIdentificacion = request.Campos.FirstOrDefault(c =>
                string.Equals(c.NombreCampo, "Destinatario_Externo_id_Dest_Ext", StringComparison.OrdinalIgnoreCase));

            if (long.TryParse(campoIdentificacion?.Valor, out var parsed) && parsed > 0)
            {
                return parsed;
            }

            return 0;
        }

        private static long GetRemitDestInternoId(RegistrarRadicacionEntranteRequestDto request)
        {
            if ((request.Destinatario?.id_Remit_Dest_Int ?? 0) > 0)
            {
                return request.Destinatario!.id_Remit_Dest_Int;
            }

            var campoInterno = request.Campos.FirstOrDefault(c =>
                string.Equals(c.NombreCampo, "Remit_Dest_Interno_id_Remit_Dest_Int", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.NombreCampo, "id_remit_dest_int", StringComparison.OrdinalIgnoreCase));

            if (long.TryParse(campoInterno?.Valor, out var parsed) && parsed > 0)
            {
                return parsed;
            }

            return 0;
        }

        private static int ResolveIdAreaRemitDestInterno(RegistrarRadicacionEntranteRequestDto request, ParametrosRadicadosDto parametrosBackendResult)
        {
            var campoIdArea = request.Campos.FirstOrDefault(c =>
                string.Equals(c.NombreCampo, "Id_area_remit_dest_interno", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.NombreCampo, "ID_AREA", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.NombreCampo, "id_area", StringComparison.OrdinalIgnoreCase));
            if (int.TryParse(campoIdArea?.Valor, out var idArea) && idArea > 0)
            {
                return idArea;
            }

            return parametrosBackendResult.NombreAreaRemitdest.IdArea > 0 ? parametrosBackendResult.NombreAreaRemitdest.IdArea : 0;
        }

        private static DateTime ResolveFechaVence(RegistrarRadicacionEntranteRequestDto request)
        {
            if (DateTime.TryParse(request.FECHALIMITERESPUESTA, out var fecha))
            {
                return fecha.Date;
            }

            var campoFecha = request.Campos.FirstOrDefault(c =>
                string.Equals(c.NombreCampo, "FECHALIMITERESPUESTA", StringComparison.OrdinalIgnoreCase));
            if (DateTime.TryParse(campoFecha?.Valor, out fecha))
            {
                return fecha.Date;
            }

            return DateTime.UtcNow.Date;
        }
    }

    public sealed class RegistroSolicitudRespuestaBuildResult
    {
        public RegistroSolicitudRespuestaBuildResult(IReadOnlyList<RegistroSolicitudRespuestaCampo> campos)
        {
            Campos = campos;
        }

        public IReadOnlyList<RegistroSolicitudRespuestaCampo> Campos { get; }
    }

    public sealed class RegistroSolicitudRespuestaCampo
    {
        public RegistroSolicitudRespuestaCampo(object? valor, params string[] candidatos)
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
