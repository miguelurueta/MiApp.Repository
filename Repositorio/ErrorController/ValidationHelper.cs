using System;
using System.Collections.Generic;
namespace MiApp.Repository.ErrorController
{
    public class ValidationHelper
    {
        /// <summary>
        /// Construye un AppResponse con errores de validación.
        /// </summary>
        /// <param name="mensaje">Mensaje general de error.</param>
        /// <param name="errores">Uno o varios errores de validación.</param>
        public static AppResponse<object> BuildValidationErrorResponse(string mensaje, params ValidationError[] errores)
        {
            var listaErroresTexto = new List<string>();
            var listaErroresValidacion = new List<ValidationError>();

            if (errores != null && errores.Length > 0)
            {
                foreach (var e in errores)
                {
                    listaErroresTexto.Add($"{e.Field}: {e.Message}");
                    listaErroresValidacion.Add(e);
                }
            }

            return new AppResponse<object>
            {
                Success = false,
                Message = mensaje,
                ErrorMessage = mensaje,
                Data = null,
                Errors = listaErroresTexto,
                Meta = new AppMeta
                {
                    ValidationErrors = listaErroresValidacion
                }
            };
        }

        /// <summary>
        /// Crea rápidamente un ValidationError.
        /// </summary>
        public static ValidationError CreateError(
            string field,
            string message,
            string type = "Required",
            object? attemptedValue = null)
        {
            return new ValidationError
            {
                Field = field,
                Message = message,
                Type = type,
                AttemptedValue = attemptedValue ?? ""
            };
        }
    }
}
