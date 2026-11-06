using MiApp.DTOs.DTOs.Radicacion.Tramite;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRegistroEstadoIniciallBuilder
    {
        /// <summary>Conserva el contrato Build de consumidores existentes y delega en la construccion descriptiva del registro.</summary>
        /// <param name="request">Solicitud documental canonica cuya informacion se convierte en campos persistidos.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion del tramite y fecha operativa resueltas en backend.</param>
        /// <param name="plantilla">Configuracion persistida de la plantilla de Radicacion.</param>
        /// <param name="idUsuarioRadicador">Identificador radicador relacionado con el actor autenticado.</param>
        /// <param name="idRadicadoPlantilla">Identificador persistido de la fila documental.</param>
        /// <param name="consecutivo">Numero consecutivo generado para el alta.</param>
        /// <param name="consecutivoRadicadoTexto">Consecutivo completo generado para el documento.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        RegistroEstadoIniciallBuildResult Build(
            RegistrarRadicacionEntranteRequestDto request,
            ParametrosRadicadosDto parametrosBackendResult,
            SystemPlantillaRadicado plantilla,
            int idUsuarioRadicador,
            int idRadicadoPlantilla,
            int consecutivo,
            string consecutivoRadicadoTexto);

        /// <summary>Construye el estado activo inicial de Radicacion con radicador y fecha operativa backend.</summary>
        /// <param name="request">Solicitud documental canonica cuya informacion se convierte en campos persistidos.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion del tramite y fecha operativa resueltas en backend.</param>
        /// <param name="plantilla">Configuracion persistida de la plantilla de Radicacion.</param>
        /// <param name="idUsuarioRadicador">Identificador radicador relacionado con el actor autenticado.</param>
        /// <param name="idRadicadoPlantilla">Identificador persistido de la fila documental.</param>
        /// <param name="consecutivo">Numero consecutivo generado para el alta.</param>
        /// <param name="consecutivoRadicadoTexto">Consecutivo completo generado para el documento.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        RegistroEstadoIniciallBuildResult ConstruirEstadoInicialRadicacion(
            RegistrarRadicacionEntranteRequestDto request,
            ParametrosRadicadosDto parametrosBackendResult,
            SystemPlantillaRadicado plantilla,
            int idUsuarioRadicador,
            int idRadicadoPlantilla,
            int consecutivo,
            string consecutivoRadicadoTexto);
    }

    public sealed class RegistroEstadoIniciallBuilder : IRegistroEstadoIniciallBuilder
    {
        /// <summary>Conserva el contrato Build de consumidores existentes y delega en la construccion descriptiva del registro.</summary>
        /// <param name="request">Solicitud documental canonica cuya informacion se convierte en campos persistidos.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion del tramite y fecha operativa resueltas en backend.</param>
        /// <param name="plantilla">Configuracion persistida de la plantilla de Radicacion.</param>
        /// <param name="idUsuarioRadicador">Identificador radicador relacionado con el actor autenticado.</param>
        /// <param name="idRadicadoPlantilla">Identificador persistido de la fila documental.</param>
        /// <param name="consecutivo">Numero consecutivo generado para el alta.</param>
        /// <param name="consecutivoRadicadoTexto">Consecutivo completo generado para el documento.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        public RegistroEstadoIniciallBuildResult Build(
            RegistrarRadicacionEntranteRequestDto request,
            ParametrosRadicadosDto parametrosBackendResult,
            SystemPlantillaRadicado plantilla,
            int idUsuarioRadicador,
            int idRadicadoPlantilla,
            int consecutivo,
            string consecutivoRadicadoTexto)
            => ConstruirEstadoInicialRadicacion(request, parametrosBackendResult, plantilla, idUsuarioRadicador, idRadicadoPlantilla, consecutivo, consecutivoRadicadoTexto);

        /// <summary>Construye el estado activo inicial de Radicacion con radicador y fecha operativa backend.</summary>
        /// <param name="request">Solicitud documental canonica cuya informacion se convierte en campos persistidos.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion del tramite y fecha operativa resueltas en backend.</param>
        /// <param name="plantilla">Configuracion persistida de la plantilla de Radicacion.</param>
        /// <param name="idUsuarioRadicador">Identificador radicador relacionado con el actor autenticado.</param>
        /// <param name="idRadicadoPlantilla">Identificador persistido de la fila documental.</param>
        /// <param name="consecutivo">Numero consecutivo generado para el alta.</param>
        /// <param name="consecutivoRadicadoTexto">Consecutivo completo generado para el documento.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        public RegistroEstadoIniciallBuildResult ConstruirEstadoInicialRadicacion(
            RegistrarRadicacionEntranteRequestDto request,
            ParametrosRadicadosDto parametrosBackendResult,
            SystemPlantillaRadicado plantilla,
            int idUsuarioRadicador,
            int idRadicadoPlantilla,
            int consecutivo,
            string consecutivoRadicadoTexto)
        {
            try
            {
                var remitDestInternoId = GetRemitDestInternoId(request);
                var tipoDocEntrante = ResolveTipoDocEntrante(request, parametrosBackendResult);
                var now = ValoresInternosAltaRadicacion.ObtenerFechaOperativa(parametrosBackendResult);

                var campos = new List<RegistroEstadoIniciallCampo>
                {
                    new(request.IdPlantilla, "system_plantilla_radicado_id_Plantilla", "System_Plantilla_Radicado_id_Plantilla", "id_plantilla"),
                    new(idRadicadoPlantilla, "id_radicado", "id_radicado_plantilla"),
                    new(consecutivoRadicadoTexto, "consecutivo_radicado"),
                    new(consecutivo, "consecutivo"),
                    new(now, "fecha_registro"),
                    new(now.ToUniversalTime(), "fecha_registro_utc"),
                    new(0, "estado"),
                    new(GetRemitenteTexto(request), "remitente"),
                    new(idUsuarioRadicador, "id_usuario_radicado", "id_usuario"),
                    new(remitDestInternoId, "ID_REMIT_DEST_INT", "id_remit_dest_int", "Remit_Dest_Interno_id_Remit_Dest_Int"),
                    new(0, "id_tarea_workflow"),
                    new(tipoDocEntrante, "tipo_doc_entrante_id_Tipo_Doc_Entrante"),
                    new(ResolveTipoPlantillaRadicado(request, plantilla), "tipo_plantilla_radicado"),
                    new(string.Empty, "log_error_wf_asing")
                };

                return new RegistroEstadoIniciallBuildResult(campos);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"RegistroEstadoIniciallBuilder.Build fallo: {ex.Message}", ex);
            }
        }

        private static string GetRemitenteNombre(RegistrarRadicacionEntranteRequestDto request)
        {
            return request.Remitente?.Nombre?.Trim() ?? string.Empty;
        }

        private static string GetRemitenteTexto(RegistrarRadicacionEntranteRequestDto request)
        {
            var nombre = GetRemitenteNombre(request);
            if (string.IsNullOrWhiteSpace(nombre))
            {
                return request.Remitente?.id_Dest_Ext > 0
                    ? request.Remitente.id_Dest_Ext.ToString()
                    : string.Empty;
            }

            return nombre;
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

        private static int? ResolveTipoDocEntrante(RegistrarRadicacionEntranteRequestDto request, ParametrosRadicadosDto parametrosBackendResult)
        {
            if (request.Tipo_tramite?.tipo_doc_entrante > 0)
            {
                return request.Tipo_tramite.tipo_doc_entrante;
            }

            var campoTipoDocEntrante = request.Campos.FirstOrDefault(c =>
                string.Equals(c.NombreCampo, "tipo_doc_entrante_id_tipo_doc_entrante", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.NombreCampo, "tipo_doc_entrante", StringComparison.OrdinalIgnoreCase));
            if (int.TryParse(campoTipoDocEntrante?.Valor, out var idTipoDoc) && idTipoDoc > 0)
            {
                return idTipoDoc;
            }

            return parametrosBackendResult.TipoDocEntrante.IdTipoDocEntrante > 0
                ? parametrosBackendResult.TipoDocEntrante.IdTipoDocEntrante
                : null;
        }

        private static int ResolveTipoPlantillaRadicado(
            RegistrarRadicacionEntranteRequestDto request,
            SystemPlantillaRadicado plantilla)
        {
            var tipoPlantillaBackend = plantilla.Tipo_Plantilla?.Trim() ?? string.Empty;
            if (tipoPlantillaBackend.Contains("ENTRANTE", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }

            if (tipoPlantillaBackend.Contains("SALIENTE", StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }

            var idTipoPlantilla = request.TipoPlantillaRadicado?.IdTipoPlantillaRdicado ?? 0;
            if (idTipoPlantilla > 0)
            {
                return idTipoPlantilla;
            }

            var campoTipoPlantilla = request.Campos.FirstOrDefault(c =>
                string.Equals(c.NombreCampo, "Tipo_radicado_plantilla", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.NombreCampo, "tipo_plantilla_radicado", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.NombreCampo, "IdTipoPlantillaRdicado", StringComparison.OrdinalIgnoreCase));
            if (int.TryParse(campoTipoPlantilla?.Valor, out var parsed) && parsed > 0)
            {
                return parsed;
            }

            return 1;
        }
    }

    public sealed class RegistroEstadoIniciallBuildResult
    {
        public RegistroEstadoIniciallBuildResult(IReadOnlyList<RegistroEstadoIniciallCampo> campos)
        {
            Campos = campos;
        }

        public IReadOnlyList<RegistroEstadoIniciallCampo> Campos { get; }
    }

    public sealed class RegistroEstadoIniciallCampo
    {
        public RegistroEstadoIniciallCampo(object? valor, params string[] candidatos)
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
