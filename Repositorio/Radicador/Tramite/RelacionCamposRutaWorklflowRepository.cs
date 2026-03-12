using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.RelacionCamposRutaWorklflow;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    /// <summary>
    /// Consulta los campos relacionados entre plantilla de radicacion y ruta de workflow.
    /// </summary>
    public interface IRelacionCamposRutaWorklflowRepository
    {
        /// <summary>
        /// Obtiene el listado de campos relacionados para una plantilla y ruta.
        /// </summary>
        /// <param name="idPlantillaRadicado">Id de plantilla de radicacion.</param>
        /// <param name="idRuta">Id de ruta workflow.</param>
        /// <param name="defaultDbAlias">Alias de base de datos.</param>
        /// <returns>AppResponses con lista de campos relacionados.</returns>
        Task<AppResponses<List<RelacionCamposRutaWorklflow>>> SolicitaCamposRelacionRutaPlantillaAsync(
            int idPlantillaRadicado,
            int idRuta,
            string defaultDbAlias);
    }

    public sealed class RelacionCamposRutaWorklflowRepository : IRelacionCamposRutaWorklflowRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public RelacionCamposRutaWorklflowRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <inheritdoc />
        public async Task<AppResponses<List<RelacionCamposRutaWorklflow>>> SolicitaCamposRelacionRutaPlantillaAsync(
            int idPlantillaRadicado,
            int idRuta,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            }

            if (idPlantillaRadicado <= 0)
            {
                return Validation("idPlantillaRadicado", "idPlantillaRadicado requerido");
            }

            if (idRuta <= 0)
            {
                return Validation("idRuta", "idRuta requerido");
            }

            try
            {
                var options = new QueryOptions
                {
                    TableName = "ra_relacion_ruta_plantilla rrr",
                    Columns =
                    [
                        "rcr.NOMBRE_CAMPO_PLANTILLA AS NombreCampoPlantilla",
                        "rcr.TIPO_CAMPO_PLANTILLA AS TipoCampoPlantilla",
                        "rcr.DIMENSION_CAMPO_PLANTILLA AS DimensionCampoPlantilla",
                        "rcr.NOMBRE_CAMPO_RUTA AS NombreCampoRuta",
                        "rcr.TIPO_CAMPO_RUTA AS TipoCampoRuta",
                        "rcr.DIMENSION_CAMPO_RUTA AS DimensionCampoRuta"
                    ],
                    Joins =
                    [
                        "INNER JOIN ra_campos_relacionados_ruta_plantilla rcr ON (rcr.RA_RELACION_RUTA_PLANTILLA_ID_RELACION_RUTA_PLANTILLA = rrr.ID_RELACION_RUTA_PLANTILLA)"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        { "system_plantilla_radicado_id_Plantilla", idPlantillaRadicado },
                        { "ID_RUTA", idRuta }
                    },
                    DefaultAlias = defaultDbAlias
                };

                var queryResult = await _dapperCrudEngine.GetAllAsync<RelacionCamposRutaWorklflow>(options);

                if (queryResult == null || !queryResult.Success)
                {
                    return new AppResponses<List<RelacionCamposRutaWorklflow>>
                    {
                        success = false,
                        message = "Error al consultar campos relacionados plantilla-ruta",
                        data = [],
                        errors =
                        [
                            new AppError
                            {
                                Type = "Solicitud",
                                Field = "idPlantillaRadicado",
                                Message = queryResult?.Message ?? "Sin respuesta de base de datos"
                            }
                        ]
                    };
                }

                var data = (queryResult.Data ?? []).ToList();
                foreach (var item in data)
                {
                    item.DatoCampoPlantilla ??= string.Empty;
                }

                if (data.Count == 0)
                {
                    return new AppResponses<List<RelacionCamposRutaWorklflow>>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = [],
                        errors = []
                    };
                }

                return new AppResponses<List<RelacionCamposRutaWorklflow>>
                {
                    success = true,
                    message = "OK",
                    data = data,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<RelacionCamposRutaWorklflow>>
                {
                    success = false,
                    message = "Error inesperado al consultar campos relacionados plantilla-ruta",
                    data = [],
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "idPlantillaRadicado",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static AppResponses<List<RelacionCamposRutaWorklflow>> Validation(string field, string message)
        {
            return new AppResponses<List<RelacionCamposRutaWorklflow>>
            {
                success = false,
                message = message,
                data = [],
                errors =
                [
                    new AppError
                    {
                        Type = "Validation",
                        Field = field,
                        Message = message
                    }
                ]
            };
        }
    }
}
