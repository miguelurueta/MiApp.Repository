using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Workflow.BandejaCorrespondencia;

namespace MiApp.Repository.Repositorio.Workflow.BandejaCorrespondencia
{
    /// <summary>
    /// Valida los parametros de entrada requeridos para consultar columnas dinamicas por ruta workflow.
    /// </summary>
    public sealed class WorkflowRouteColumnConfigValidator
    {
        /// <summary>
        /// Valida la solicitud antes de ejecutar la consulta.
        /// </summary>
        /// <param name="request">Solicitud de columnas por ruta workflow.</param>
        /// <returns>Lista de errores de validacion. Retorna vacio cuando la solicitud es valida.</returns>
        public List<AppError> Validate(WorkflowRouteColumnConfigRequestDto? request)
        {
            var errors = new List<AppError>();

            if (request == null)
            {
                errors.Add(new AppError
                {
                    Type = "Validation",
                    Field = "request",
                    Message = "Request requerido"
                });

                return errors;
            }

            if (string.IsNullOrWhiteSpace(request.DefaultDbAlias))
            {
                errors.Add(new AppError
                {
                    Type = "Validation",
                    Field = "DefaultDbAlias",
                    Message = "DefaultDbAlias requerido"
                });
            }

            if (request.IdRutaWorkflow <= 0)
            {
                errors.Add(new AppError
                {
                    Type = "Validation",
                    Field = "IdRutaWorkflow",
                    Message = "IdRutaWorkflow requerido"
                });
            }

            return errors;
        }
    }
}
