using MiApp.Models.Models.Home.Menu;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
namespace MiApp.Repository.Repositorio.Home.Menu
{
    public interface IMenuR
    {
        Task<AppResponse<List<RaMenuPrincipal>>> SolicitaEstructuraMenuPrincipal(string tipoModulo, string defaultDbAlias);

    }

    public class MenuR : IMenuR
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;


        public MenuR(IDapperCrudEngine daperCrudEngine)
        {
            _dapperCrudEngine = daperCrudEngine;

        }

        // ============================================================
        // 1️⃣ Solicita estructura del menú principal
        // ============================================================
        public async Task<AppResponse<List<RaMenuPrincipal>>> SolicitaEstructuraMenuPrincipal(
     string tipoModulo,
     string defaultDbAlias)
        {
            var resultado = new QueryResult<RaMenuPrincipal>();

            try
            {
                // ⚠ Validación correcta del tipo de módulo
                //if (string.IsNullOrWhiteSpace(tipoModulo))
                //{
                //    return new AppResponse<List<RaMenuPrincipal>>
                //    {
                //        Success = false,
                //        Message = $"Imposible detectar el tipo módulo. ({tipoModulo})",
                //        ErrorMessage = $"Tipo módulo inválido ({tipoModulo})",
                //        Data = null
                //    };
                //}
                var filters = new Dictionary<string, object> { };
                if (tipoModulo != "")
                {
                    filters.Add("TipoModulo", tipoModulo);
                    

                }

                var queryOptions = new QueryOptions
                {
                    TableName = "ra_menu_principal",
                    Filters = filters,
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField { Column = "idpadre", Direction = "ASC" },
                new OrderByField { Column = "orden", Direction = "ASC" }
            },
                    DefaultAlias = defaultDbAlias
                };

                // 🔍 Consulta tipada DAPER
                resultado = await _dapperCrudEngine.GetAllAsync<RaMenuPrincipal>(queryOptions);

                if (resultado.Success && resultado.Data != null && resultado.Data.Any())
                {
                    return new AppResponse<List<RaMenuPrincipal>>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultado.Data.ToList(),   // 🔥 retorna lista correctamente
                        Meta = AppMetaBuilder.Build(resultado, 1, 1, "MenuR.SolicitaEstructuraMenuPrincipal", "")
                    };
                }

                // ❗ Cuando no hay registros
                return new AppResponse<List<RaMenuPrincipal>>
                {
                    Success = false,
                    Message = "Imposible encontrar el registro del menú principal.",
                    ErrorMessage = resultado.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "MenuR.SolicitaEstructuraMenuPrincipal", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<RaMenuPrincipal>>
                {
                    Success = false,
                    Message = "Error general consultando el registro de menú principal.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "MenuR.SolicitaEstructuraMenuPrincipal", "")
                };
            }
        }

    }
}
