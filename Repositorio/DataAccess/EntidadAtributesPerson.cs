namespace MiApp.Repository.Repositorio.DataAccess
{
    using System;
    using System.ComponentModel.DataAnnotations;

    public class EntidadAtributesPerson
    {
        // Puedes agregar propiedades aquí si es necesario
    }

    [AttributeUsage(AttributeTargets.Property)]
    public class UniqueAttribute : ValidationAttribute
    {
        public override bool IsValid(object value)
        {
            // Aquí puedes retornar True siempre si la validación es externa
            return true;
        }
    }

  

}
