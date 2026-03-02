using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.GestorDocumental.usuario;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;


namespace MiApp.Repository.Repositorio.GestorDocumental.usuario
{
    public interface IUsuarioCaracterizacionRepository
    {
        Task<AppResponses<List<RemitenteConArea>>> SolicitaCaracterizacionDestinatarioInterno(string defaultDbAlias, int idRemitDestInterno);
    }

    public class UsuarioCaracterizacionRepository : IUsuarioCaracterizacionRepository
    {
        private readonly IDapperCrudEngine _daperCrudEngine;

        public UsuarioCaracterizacionRepository(IDapperCrudEngine daperCrudEngine)
        {
            _daperCrudEngine = daperCrudEngine;
        }

        public async Task<AppResponses<List<RemitenteConArea>>> SolicitaCaracterizacionDestinatarioInterno(string defaultDbAlias, int idRemitDestInterno)
        {
            try
            {
                var options = new QueryOptions
                {
                    TableName = "remit_dest_interno AS rdi",
                    Columns = new List<string>
            {
                "rdi.id_Remit_Dest_Int AS IdRemitente",
                "rdi.Nombre_Remitente AS NombreRemitente",
                "rdi.Cargo_Remite AS CargoRemite",
                "rdi.Correo_Electronico AS CorreoElectronico",
                "rdi.TELEFONO_USUARIO AS TelefonoUsuario",
                "rdi.IDENTIFICACION AS Identificacion",
                "rdi.DIRECCION AS Direccion",
                "ad.Nombre_Area AS NombreArea",
                "ad.Descripcion AS DescripcionArea"
            },
                    Joins = new List<string>
            {
                "INNER JOIN areas_depart_radicacion AS ad ON ad.Codigo_Area = rdi.Areas_Dep_Radicacion_id_Areas_Dep"
            },
                    Filters = new Dictionary<string, object> { { "rdi.id_Remit_Dest_Int", idRemitDestInterno } },
                    DefaultAlias = defaultDbAlias
                };

                var resultado = await _daperCrudEngine.GetAllAsync<RemitenteConArea>(options);

                if (resultado == null || !resultado.Success || resultado.Data == null)
                {
                    return new AppResponses<List<RemitenteConArea>>
                    {
                        success = false,
                        message = "Error al consultar caracterización de usuarios",
                        errors = new[] { 
                            new AppError {
                                Field="id_Remit_Dest_Int", 
                                Message= resultado?.Message ?? "",
                                Type="Detalle usuario remit dest interno"
                            }
                        } ,
                        data = new List<RemitenteConArea>()
                    };
                }

                // Conversión explícita de IEnumerable a List
                var lista = resultado.Data.ToList();

                return new AppResponses<List<RemitenteConArea>>
                {
                    success = true,
                    message = "OK",
                    data = lista,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<RemitenteConArea>>
                {
                    success = false,
                    message = "Error inesperado al obtener caracterización de usuarios",
                    errors = new[] {
                            new AppError {
                                Field="id_Remit_Dest_Int",
                                Message="Error inesperado al obtener caracterización de usuarios " + ex.Message,
                                Type="Detalle usuario remit dest interno"
                            }
                        },
                    data = new List<RemitenteConArea>()
                };
            }
        }

    }


}
