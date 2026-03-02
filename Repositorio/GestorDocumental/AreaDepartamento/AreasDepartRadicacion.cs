
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace MiApp.Repository.Repositorio.GestorDocumental.AreaDepartamento
{
  
    [Table("areas_depart_radicacion")]
    public class AreasDepartRadicacion
    {
        [Key]
        public int Codigo_Area { get; set; }

        [Required]
        public int Registro_Organigrama_Id_Organigrama { get; set; }

        [Required]
        [StringLength(100)]
        public string Nombre_Area { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Descripcion { get; set; }

        [Required]
        public int Estado_Area { get; set; }

        [Required]
        [StringLength(45)]
        public string Codigo_Arbitrario { get; set; } = string.Empty;

        [Required]
        public int Consecutivo_Serie { get; set; }

        [Required]
        public int CONSECUTIVO_AREA { get; set; }

        [Required]
        public int Estado_Area_Pqr { get; set; }

        [Required]
        public int Estado_Publico_Area { get; set; }

        public int? Area_padre { get; set; }
    }

}
