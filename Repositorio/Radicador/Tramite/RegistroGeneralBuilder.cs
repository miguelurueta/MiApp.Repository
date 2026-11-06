namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRegistroGeneralBuilder
    {
        /// <summary>Conserva el contrato Build de consumidores existentes y delega en la construccion descriptiva del registro.</summary>
        /// <param name="idPlantilla">Identificador de la plantilla backend del registro.</param>
        /// <param name="idRadicadoPlantilla">Identificador persistido de la fila documental.</param>
        /// <param name="nombrePlantilla">Nombre validado de la tabla de la plantilla.</param>
        /// <param name="consecutivoRadTexto">Consecutivo definitivo generado en la transaccion de alta.</param>
        /// <param name="consecutivoCodBarraTexto">Codigo de barras definitivo generado para el registro.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        RegistroGeneralBuildResult Build(
            int idPlantilla,
            int idRadicadoPlantilla,
            string nombrePlantilla,
            string consecutivoRadTexto,
            string consecutivoCodBarraTexto);

        /// <summary>Construye el registro general inicial con su marcador independiente del estado Workflow.</summary>
        /// <param name="idPlantilla">Identificador de la plantilla backend del registro.</param>
        /// <param name="idRadicadoPlantilla">Identificador persistido de la fila documental.</param>
        /// <param name="nombrePlantilla">Nombre validado de la tabla de la plantilla.</param>
        /// <param name="consecutivoRadTexto">Consecutivo definitivo generado en la transaccion de alta.</param>
        /// <param name="consecutivoCodBarraTexto">Codigo de barras definitivo generado para el registro.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        RegistroGeneralBuildResult ConstruirRegistroGeneral(
            int idPlantilla,
            int idRadicadoPlantilla,
            string nombrePlantilla,
            string consecutivoRadTexto,
            string consecutivoCodBarraTexto);
    }

    public sealed class RegistroGeneralBuilder : IRegistroGeneralBuilder
    {
        /// <summary>Conserva el contrato Build de consumidores existentes y delega en la construccion descriptiva del registro.</summary>
        /// <param name="idPlantilla">Identificador de la plantilla backend del registro.</param>
        /// <param name="idRadicadoPlantilla">Identificador persistido de la fila documental.</param>
        /// <param name="nombrePlantilla">Nombre validado de la tabla de la plantilla.</param>
        /// <param name="consecutivoRadTexto">Consecutivo definitivo generado en la transaccion de alta.</param>
        /// <param name="consecutivoCodBarraTexto">Codigo de barras definitivo generado para el registro.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        public RegistroGeneralBuildResult Build(
            int idPlantilla,
            int idRadicadoPlantilla,
            string nombrePlantilla,
            string consecutivoRadTexto,
            string consecutivoCodBarraTexto)
            => ConstruirRegistroGeneral(idPlantilla, idRadicadoPlantilla, nombrePlantilla, consecutivoRadTexto, consecutivoCodBarraTexto);

        /// <summary>Construye el registro general inicial con su marcador independiente del estado Workflow.</summary>
        /// <param name="idPlantilla">Identificador de la plantilla backend del registro.</param>
        /// <param name="idRadicadoPlantilla">Identificador persistido de la fila documental.</param>
        /// <param name="nombrePlantilla">Nombre validado de la tabla de la plantilla.</param>
        /// <param name="consecutivoRadTexto">Consecutivo definitivo generado en la transaccion de alta.</param>
        /// <param name="consecutivoCodBarraTexto">Codigo de barras definitivo generado para el registro.</param>
        /// <returns>Columnas y valores preparados para el INSERT parametrizado del registro correspondiente.</returns>
        public RegistroGeneralBuildResult ConstruirRegistroGeneral(
            int idPlantilla,
            int idRadicadoPlantilla,
            string nombrePlantilla,
            string consecutivoRadTexto,
            string consecutivoCodBarraTexto)
        {
            try
            {
                var campos = new List<RegistroGeneralCampo>
                {
                    new(idPlantilla, "system_plantilla_radicado_id_plantilla", "System_Plantilla_Radicado_id_Plantilla", "id_plantilla"),
                    new(idRadicadoPlantilla, "id_radicado_plantilla", "id_radicado"),
                    new(nombrePlantilla, "nombre_plantilla", "Nombre_Plantilla", "nombre_plantilla_radicado", "Nombre_plantilla_radicado"),
                    new(consecutivoRadTexto, "consecutivo", "Consecutivo_Rad"),
                    new(consecutivoCodBarraTexto, "codbarra", "Consecutivo_CodBarra"),
                    new(0, "flag_flow", "Flag_Flow")
                };

                return new RegistroGeneralBuildResult(campos);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"RegistroGeneralBuilder.Build fallo: {ex.Message}", ex);
            }
        }
    }

    public sealed class RegistroGeneralBuildResult
    {
        public RegistroGeneralBuildResult(IReadOnlyList<RegistroGeneralCampo> campos)
        {
            Campos = campos;
        }

        public IReadOnlyList<RegistroGeneralCampo> Campos { get; }
    }

    public sealed class RegistroGeneralCampo
    {
        public RegistroGeneralCampo(object? valor, params string[] candidatos)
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
