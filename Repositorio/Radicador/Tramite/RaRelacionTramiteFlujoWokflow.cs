using MySqlX.XDevAPI.Relational;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using static Mysqlx.Expect.Open.Types.Condition.Types;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{

    [Table("ra_relacion_tramite_flujo_wokflow")]
    public class RaRelacionTramiteFlujoWokflow
    {
        [Key]
        public int ID_RELACION_TRAMITE { get; set; }

        [Required]
        public int system_plantilla_radicado_id_Plantilla { get; set; }

        [Required]
        public int tipo_doc_entrante_id_Tipo_Doc_Entrante { get; set; }

        [Required]
        public int ID_WF_FLUJO_TRABAJO { get; set; }

        [Required]
        public int ESTADO_RELACION { get; set; }

        [Required]
        [StringLength(60)]
        public string NOMBRE_FLUJO_TRABAJO { get; set; } = string.Empty;
    }


}
