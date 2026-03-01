
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using System.Collections.Specialized;
using System.ComponentModel.DataAnnotations;

namespace MiApp.Repository.Repositorio.DataAccess
{
    public interface IEntidadBuilder
    {
        Task<(List<CampoParameterRegla>, Dictionary<string, object>, AppResponse<object>)> ConstruyeParametrosDinamicos(NameValueCollection form, string entidad);
        Task<(List<CampoParameterRegla>, Dictionary<string, object>, AppResponse<object>)> ConstruyeParameterEntidad<T>(T entidad);
        Task<(List<CampoParameterRegla>, Dictionary<string, object>, AppResponse<object>)> ConstruyeParametrosParameterFront(List<CamposParamterFront> CamposParamterFront, string entidad);
        Task<(List<CampoParameterRegla>, Dictionary<string, object>, AppResponse<object>)> ConstruyeParametrosParameterFrontEntidad<T>(T entidad, List<CamposParamterFront> valoresFront);
    }

    public class EntidadBuilder : IEntidadBuilder
    {
        public async Task<(List<CampoParameterRegla>, Dictionary<string, object>, AppResponse<object>)> ConstruyeParametrosDinamicos(NameValueCollection form, string entidad)
        {
            try
            {
                var nombres = form.AllKeys.ToList();
                var valores = nombres.ToDictionary(k => k, k => (object)form[k]);

                // Simulación de metadatos por entidad (puedes reemplazar con lectura desde BD o JSON)
                var appResponse = new AppResponse<object>();
                var reglasPorCampo = await SolicitaReglasValidacionCampos(entidad);
                if (reglasPorCampo.Item2.Message != "YES")
                {
                    return (new List<CampoParameterRegla>(), new Dictionary<string, object>(), reglasPorCampo.Item2);
                }

                var tiposPorCampo = await SolicitaNombreTipoEstadoUnicoCampo(entidad);
                if (tiposPorCampo.Item2.Message != "YES")
                {
                    return (new List<CampoParameterRegla>(), new Dictionary<string, object>(), tiposPorCampo.Item2);
                }

                // Construir lista de CampoParameterRegla
                var campos = nombres.Select(nombre =>
                {
                    var tipoInfo = tiposPorCampo.Item1.ContainsKey(nombre)
                        ? tiposPorCampo.Item1[nombre]
                        : new CampoTipo { Tipo = "String", EsUnico = false };
                    var reglas = reglasPorCampo.Item1.ContainsKey(nombre)
                        ? reglasPorCampo.Item1[nombre]
                        : new List<string>();

                    return new CampoParameterRegla
                    {
                        Nombre = nombre,
                        CampoTipo = tipoInfo,
                        Reglas = reglas
                    };
                }).ToList();

                return (campos, valores, new AppResponse<object> { Message = "YES" });
            }
            catch (Exception ex)
            {
                return (new List<CampoParameterRegla>(),
                    new Dictionary<string, object>(),
                    new AppResponse<object> { Message = ex.Message, ErrorMessage = "Inconsistencia general funcion ConstruyeParametrosDinamicos " + ex.Message });
            }
        }

        public async Task<(List<CampoParameterRegla>, Dictionary<string, object>, AppResponse<object>)> ConstruyeParameterEntidad<T>(T entidad)
        {
            try
            {
                var tipo = typeof(T);
                var props = tipo.GetProperties();
                var valores = new Dictionary<string, object>();
                var campos = new List<CampoParameterRegla>();

                foreach (var prop in props)
                {
                    var nombre = prop.Name;
                    var valor = prop.GetValue(entidad);
                    valores[nombre] = valor;

                    var reglas = new List<string>();
                    var tipoCampo = "String";
                    var esUnico = false;

                    // Detectar tipo
                    switch (prop.PropertyType)
                    {
                        case var _ when prop.PropertyType == typeof(int) || prop.PropertyType == typeof(int?):
                            tipoCampo = "Integer";
                            break;
                        case var _ when prop.PropertyType == typeof(DateTime) || prop.PropertyType == typeof(DateTime?):
                            tipoCampo = "Date";
                            break;
                        case var _ when prop.PropertyType == typeof(bool) || prop.PropertyType == typeof(bool?):
                            tipoCampo = "Boolean";
                            break;
                        default:
                            tipoCampo = "String";
                            break;
                    }

                    // Detectar atributos
                    foreach (var attr in prop.GetCustomAttributes(true))
                    {
                        switch (attr)
                        {
                            case RequiredAttribute _:
                                reglas.Add("Required");
                                break;
                            case EmailAddressAttribute _:
                                reglas.Add("EmailAddress");
                                break;
                            case RangeAttribute _:
                                reglas.Add("Range");
                                break;
                            case UniqueAttribute _:
                                esUnico = true;
                                break;
                        }
                    }

                    campos.Add(new CampoParameterRegla
                    {
                        Nombre = nombre,
                        CampoTipo = new CampoTipo { Tipo = tipoCampo, EsUnico = esUnico },
                        Reglas = reglas
                    });
                }

                return (campos, valores, new AppResponse<object> { Message = "YES" });
            }
            catch (Exception ex)
            {
                return (new List<CampoParameterRegla>(), new Dictionary<string, object>(), new AppResponse<object> { Message = ex.Message });
            }
        }

        public async Task<(List<CampoParameterRegla>, Dictionary<string, object>, AppResponse<object>)> ConstruyeParametrosParameterFrontEntidad<T>(
            T entidad, List<CamposParamterFront> valoresFront)
        {
            try
            {
                var tipo = typeof(T);
                var props = tipo.GetProperties();
                // Convertir lista a diccionario
                var valores = valoresFront.ToDictionary(c => c.Nombrecampo, c => (object)c.Valorcampo);
                var campos = new List<CampoParameterRegla>();

                foreach (var prop in props)
                {
                    var nombre = prop.Name;

                    if (valores.ContainsKey(nombre))
                    {
                        var reglas = new List<string>();
                        var tipoCampo = "String";
                        var esUnico = false;

                        // Detectar tipo
                        switch (prop.PropertyType)
                        {
                            case var _ when prop.PropertyType == typeof(int) || prop.PropertyType == typeof(int?):
                                tipoCampo = "Integer";
                                break;
                            case var _ when prop.PropertyType == typeof(DateTime) || prop.PropertyType == typeof(DateTime?):
                                tipoCampo = "Date";
                                break;
                            case var _ when prop.PropertyType == typeof(bool) || prop.PropertyType == typeof(bool?):
                                tipoCampo = "Boolean";
                                break;
                            default:
                                tipoCampo = "String";
                                break;
                        }

                        // Detectar atributos
                        foreach (var attr in prop.GetCustomAttributes(true))
                        {
                            switch (attr)
                            {
                                case RequiredAttribute _:
                                    reglas.Add("Required");
                                    break;
                                case EmailAddressAttribute _:
                                    reglas.Add("EmailAddress");
                                    break;
                                case RangeAttribute _:
                                    reglas.Add("Range");
                                    break;
                                case UniqueAttribute _:
                                    esUnico = true;
                                    break;
                            }
                        }

                        campos.Add(new CampoParameterRegla
                        {
                            Nombre = nombre,
                            CampoTipo = new CampoTipo { Tipo = tipoCampo, EsUnico = esUnico },
                            Reglas = reglas
                        });
                    }
                }

                return (campos, valores, new AppResponse<object> { Message = "YES", Success = true });
            }
            catch (Exception ex)
            {
                return (new List<CampoParameterRegla>(),
                    new Dictionary<string, object>(),
                    new AppResponse<object> { Message = "Error", ErrorMessage = ex.Message, Success = false });
            }
        }

        public async Task<(List<CampoParameterRegla>, Dictionary<string, object>, AppResponse<object>)> ConstruyeParametrosParameterFront(
            List<CamposParamterFront> CamposParamterFront, string entidad)
        {
            try
            {
                var valores = CamposParamterFront.ToDictionary(c => c.Nombrecampo, c => (object)c.Valorcampo);
                var reglasPorCampo = await SolicitaReglasValidacionCampos(entidad);
                if (reglasPorCampo.Item2.Message != "YES")
                {
                    return (new List<CampoParameterRegla>(), new Dictionary<string, object>(), reglasPorCampo.Item2);
                }

                var tiposPorCampo = await SolicitaNombreTipoEstadoUnicoCampo(entidad);
                if (tiposPorCampo.Item2.Message != "YES")
                {
                    return (new List<CampoParameterRegla>(), new Dictionary<string, object>(), tiposPorCampo.Item2);
                }

                var campos = valores.Keys.Select(nombre =>
                {
                    var tipoInfo = tiposPorCampo.Item1.ContainsKey(nombre)
                        ? tiposPorCampo.Item1[nombre]
                        : new CampoTipo { Tipo = "String", EsUnico = false };
                    var reglas = reglasPorCampo.Item1.ContainsKey(nombre)
                        ? reglasPorCampo.Item1[nombre]
                        : new List<string>();

                    return new CampoParameterRegla
                    {
                        Nombre = nombre,
                        CampoTipo = tipoInfo,
                        Reglas = reglas
                    };
                }).ToList();

                return (campos, valores, new AppResponse<object> { Message = "YES" });
            }
            catch (Exception ex)
            {
                return (new List<CampoParameterRegla>(),
                    new Dictionary<string, object>(),
                    new AppResponse<object> { Message = ex.Message, ErrorMessage = "Error en ConstruirParametrosFlexible: " + ex.Message });
            }
        }

        private async Task<(Dictionary<string, List<string>>, AppResponse<object>)> SolicitaReglasValidacionCampos(string entidad)
        {
            var result = "";
            try
            {
                switch (entidad.ToLower())
                {
                    case "usuario":
                        return (
                            new Dictionary<string, List<string>>
                            {
                            {"email", new List<string> { "Required", "EmailAddress" }},
                            {"Password", new List<string> { "Required" }},
                            {"nombre", new List<string> { "Required" }},
                            {"RolId", new List<string> { "Required", "Range" }}
                            },
                            new AppResponse<object> { Message = "YES" }
                        );
                    case "producto":
                        return (
                            new Dictionary<string, List<string>>
                            {
                            {"nombre", new List<string> { "Required" }},
                            {"Precio", new List<string> { "Required", "Range" }},
                            {"CategoriaId", new List<string> { "Required" }}
                            },
                            new AppResponse<object> { Message = "YES" }
                        );
                    default:
                        return (new Dictionary<string, List<string>>(), new AppResponse<object> { Message = "YES" });
                }
            }
            catch (Exception ex)
            {
                return (
                    new Dictionary<string, List<string>>(),
                    new AppResponse<object> { Message = ex.Message, ErrorMessage = "Inconsistencia general funcion SolicitaReglasValidacionCampos " + ex.Message }
                );
            }
        }

        private async Task<(Dictionary<string, CampoTipo>, AppResponse<object>)> SolicitaNombreTipoEstadoUnicoCampo(string entidad)
        {
            try
            {
                switch (entidad.ToLower())
                {
                    case "usuario":
                        return (
                            new Dictionary<string, CampoTipo>
                            {
                            { "email", new CampoTipo { Tipo = "String", EsUnico = true } },
                            { "Password", new CampoTipo { Tipo = "String", EsUnico = false } },
                            { "nombre", new CampoTipo { Tipo = "String", EsUnico = false } },
                            { "RolId", new CampoTipo { Tipo = "Integer", EsUnico = false } }
                            },
                            new AppResponse<object> { Message = "YES" }
                        );
                    case "producto":
                        return (
                            new Dictionary<string, CampoTipo>
                            {
                            { "nombre", new CampoTipo { Tipo = "String", EsUnico = true } },
                            { "Precio", new CampoTipo { Tipo = "Decimal", EsUnico = false } },
                            { "CategoriaId", new CampoTipo { Tipo = "Integer", EsUnico = false } }
                            },
                            new AppResponse<object> { Message = "YES" }
                        );
                    default:
                        return (new Dictionary<string, CampoTipo>(), new AppResponse<object> { Message = "YES" });
                }
            }
            catch (Exception ex)
            {
                return (
                    new Dictionary<string, CampoTipo>(),
                    new AppResponse<object> { Message = ex.Message, ErrorMessage = "Inconsistencia general función SolicitaNombreTipoEstadoUnicoCampo: " + ex.Message }
                );
            }
        }
    }

}
