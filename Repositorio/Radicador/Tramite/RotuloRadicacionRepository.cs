using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.Tramite;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRotuloRadicacionRepository
    {
        Task<AppResponses<RotuloRadicacionData>> SolicitaDatosRotulo(
            long idEstadoRadicado,
            int idUsuarioRadicador,
            string defaultDbAlias);

        Task<AppResponses<RotuloRadicacionData>> SolicitaDatosRotuloPorConsecutivo(
            string consecutivoRadicado,
            int idUsuarioRadicador,
            string defaultDbAlias);
    }

    public sealed class RotuloRadicacionRepository : IRotuloRadicacionRepository
    {
        private const int MaxCamposDinamicos = 64;
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public RotuloRadicacionRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponses<RotuloRadicacionData>> SolicitaDatosRotulo(
            long idEstadoRadicado,
            int idUsuarioRadicador,
            string defaultDbAlias)
        {
            if (idEstadoRadicado <= 0)
            {
                return Failure("RADICACION_ROTULO_VALIDATION", "IdEstadoRadicado requerido", "idEstadoRadicado");
            }

            if (idUsuarioRadicador <= 0)
            {
                return Failure("RADICACION_ROTULO_VALIDATION", "IdUsuarioRadicador requerido", "idUsuarioRadicador");
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Failure("RADICACION_ROTULO_VALIDATION", "DefaultDbAlias requerido", "defaultDbAlias");
            }

            try
            {
                var registro = await SolicitaRegistro(idEstadoRadicado, idUsuarioRadicador, defaultDbAlias);
                if (!registro.success || registro.data == null)
                {
                    return Failure(
                        "RADICACION_ROTULO_NOT_FOUND",
                        "Radicado no encontrado",
                        "idEstadoRadicado",
                        "No fue posible generar el rotulo porque el radicado no existe o no pertenece al usuario.");
                }

                return await ConstruyeDatosRotulo(registro.data, defaultDbAlias);
            }
            catch
            {
                return Failure(
                    "RADICACION_ROTULO_REPOSITORY_ERROR",
                    "Error tecnico sanitizado",
                    "rotulo",
                    "No fue posible resolver los datos del rotulo para el radicado seleccionado.",
                    "Exception");
            }
        }

        public async Task<AppResponses<RotuloRadicacionData>> SolicitaDatosRotuloPorConsecutivo(
            string consecutivoRadicado,
            int idUsuarioRadicador,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(consecutivoRadicado))
            {
                return Failure("RADICACION_ROTULO_VALIDATION", "Consecutivo radicado requerido", "consecutivoRadicado");
            }

            if (idUsuarioRadicador <= 0)
            {
                return Failure("RADICACION_ROTULO_VALIDATION", "IdUsuarioRadicador requerido", "idUsuarioRadicador");
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Failure("RADICACION_ROTULO_VALIDATION", "DefaultDbAlias requerido", "defaultDbAlias");
            }

            var registro = await SolicitaRegistroPorConsecutivo(
                consecutivoRadicado.Trim(),
                idUsuarioRadicador,
                defaultDbAlias);
            if (!registro.success || registro.data == null || registro.data.IdEstadoRadicado <= 0)
            {
                registro = await SolicitaRegistroGeneralPorConsecutivo(
                    consecutivoRadicado.Trim(),
                    defaultDbAlias);
            }

            if (!registro.success
                || registro.data == null
                || registro.data.IdPlantilla <= 0
                || string.IsNullOrWhiteSpace(registro.data.ConsecutivoRadicado))
            {
                return Failure(
                    "RADICACION_ROTULO_NOT_FOUND",
                    "Radicado no encontrado",
                    "consecutivoRadicado",
                    "No fue posible generar el rotulo porque el radicado no existe o no pertenece al usuario.");
            }

            return await ConstruyeDatosRotulo(registro.data, defaultDbAlias);
        }

        private async Task<AppResponses<RotuloRadicacionData>> ConstruyeDatosRotulo(
            RotuloRadicacionRegistroRow registro,
            string defaultDbAlias)
        {
            var nombrePlantilla = RadicacionDynamicIdentifierValidator.Resolve(
                registro.NombrePlantillaRadicado ?? string.Empty,
                "NombrePlantillaRadicado");

            var plantilla = await SolicitaPlantillaImpresion(registro.IdPlantilla, defaultDbAlias);
            if (!plantilla.success || plantilla.data == null || plantilla.data.Count == 0)
            {
                return Failure(
                    "RADICACION_ROTULO_TEMPLATE_NOT_FOUND",
                    "Plantilla de impresion no encontrada",
                    "IdPlantilla",
                    "No existe plantilla de impresion configurada para este tipo de radicado.");
            }

            if (plantilla.data.Count > MaxCamposDinamicos)
            {
                return Failure(
                    "RADICACION_ROTULO_TEMPLATE_TOO_LARGE",
                    "Plantilla de impresion supera el maximo soportado",
                    "plantilla_impresion_radicacion",
                    "No fue posible generar el rotulo porque la plantilla tiene demasiados campos.");
            }

            var camposValidos = plantilla.data
                .Where(x => !string.IsNullOrWhiteSpace(x.CampoPlantilla))
                .OrderBy(x => x.OrdenCampo)
                .ToList();
            foreach (var campo in camposValidos)
            {
                campo.CampoPlantilla = RadicacionDynamicIdentifierValidator.Resolve(
                    campo.CampoPlantilla!,
                    "CampoPlantilla");
            }

            var specialValues = await SolicitaValoresEspeciales(defaultDbAlias);
            var camposDinamicos = camposValidos
                .Where(c => !IsNombreEmpresa(c.CampoPlantilla))
                .ToList();

            var dynamicRow = await SolicitaValoresDinamicos(
                nombrePlantilla,
                registro.ConsecutivoRadicado ?? string.Empty,
                camposDinamicos,
                defaultDbAlias);
            if (!dynamicRow.success)
            {
                return Failure(
                    "RADICACION_ROTULO_DYNAMIC_DATA_ERROR",
                    "Datos dinamicos no resolubles",
                    "NombrePlantillaRadicado",
                    "No fue posible resolver los datos del rotulo para el radicado seleccionado.");
            }

            var row = dynamicRow.data;
            var dynamicIndex = camposDinamicos
                .Select((campo, index) => new { campo.CampoPlantilla, index })
                .ToDictionary(x => x.CampoPlantilla!, x => x.index, StringComparer.OrdinalIgnoreCase);
            var campos = camposValidos
                .Select(campo => new RotuloRadicacionCampo
                {
                    CampoPlantilla = campo.CampoPlantilla!,
                    Valor = ResolveCampoValor(campo.CampoPlantilla!, row, dynamicIndex, specialValues),
                    OrdenCampo = campo.OrdenCampo,
                    TipoLetra = campo.TipoLetra,
                    TamanoLetra = campo.TamanoLetra,
                    EjeX = campo.EjeX,
                    EjeY = campo.EjeY,
                    MaxNumeroCaracteres = campo.MaxNumeroCaracteres
                })
                .ToList();

            var codigoBarras = campos.FirstOrDefault(c =>
                string.Equals(c.CampoPlantilla, "Consecutivo_CodBarra", StringComparison.OrdinalIgnoreCase))?.Valor
                ?? registro.CodigoBarras;

            return new AppResponses<RotuloRadicacionData>
            {
                success = true,
                message = "OK",
                data = new RotuloRadicacionData
                {
                    IdEstadoRadicado = registro.IdEstadoRadicado,
                    IdRadicado = registro.IdRadicado,
                    IdPlantilla = registro.IdPlantilla,
                    ConsecutivoRadicado = registro.ConsecutivoRadicado ?? string.Empty,
                    CodigoBarras = codigoBarras,
                    NombrePlantillaRadicado = nombrePlantilla,
                    Campos = campos
                },
                errors = []
            };
        }

        private async Task<Dictionary<string, string>> SolicitaValoresEspeciales(string defaultDbAlias)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var result = await _dapperCrudEngine.GetAllAsync<RotuloRadicacionEmpresaRow>(
                    new QueryOptions
                    {
                        TableName = "Empresa_Radicacion_correspondencia",
                        RawSelect = "Nombre_Empresa AS NombreEmpresa",
                        Limit = 1,
                        DefaultAlias = defaultDbAlias
                    });

                var nombre = result.Success
                    ? result.Data?.FirstOrDefault()?.NombreEmpresa
                    : null;
                values["NOMBRE_EMPRESA"] = nombre?.Trim() ?? string.Empty;
            }
            catch
            {
                values["NOMBRE_EMPRESA"] = string.Empty;
            }

            return values;
        }

        private async Task<AppResponses<RotuloRadicacionRegistroRow>> SolicitaRegistro(
            long idEstadoRadicado,
            int idUsuarioRadicador,
            string defaultDbAlias)
        {
            var result = await _dapperCrudEngine.GetAllAsync<RotuloRadicacionRegistroRow>(
                new QueryOptions
                {
                    TableName = "ra_rad_estados_modulo_radicacion",
                    RawSelect = string.Join(", ", new[]
                    {
                        "ra_rad_estados_modulo_radicacion.id_estado_radicado AS IdEstadoRadicado",
                        "ra_rad_estados_modulo_radicacion.id_radicado AS IdRadicado",
                        "COALESCE(ra_rad_estados_modulo_radicacion.consecutivo_radicado, '') AS ConsecutivoRadicado",
                        "ra_rad_estados_modulo_radicacion.id_usuario_radicado AS IdUsuarioRadicador",
                        "ra_rad_estados_modulo_radicacion.system_plantilla_radicado_id_Plantilla AS IdPlantilla",
                        "COALESCE(spr.Nombre_Plantilla_Radicado, '') AS NombrePlantillaRadicado"
                    }),
                    Joins =
                    [
                        "INNER JOIN system_plantilla_radicado AS spr ON spr.id_Plantilla = ra_rad_estados_modulo_radicacion.system_plantilla_radicado_id_Plantilla"
                    ],
                    RawConditions =
                    [
                        "WHERE ra_rad_estados_modulo_radicacion.id_estado_radicado = @idEstadoRadicado",
                        "AND ra_rad_estados_modulo_radicacion.id_usuario_radicado = @idUsuarioRadicador"
                    ],
                    RawParameters = new Dictionary<string, object>
                    {
                        ["idEstadoRadicado"] = idEstadoRadicado,
                        ["idUsuarioRadicador"] = idUsuarioRadicador
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                });

            if (!result.Success || result.Data == null)
            {
                return Failure<RotuloRadicacionRegistroRow>(
                    "RADICACION_ROTULO_REPOSITORY_ERROR",
                    result.Message,
                    "idEstadoRadicado");
            }

            var row = result.Data.FirstOrDefault();
            return row == null
                ? Failure<RotuloRadicacionRegistroRow>(
                    "RADICACION_ROTULO_NOT_FOUND",
                    "Registro no encontrado",
                    "idEstadoRadicado")
                : Success(row);
        }

        private async Task<AppResponses<RotuloRadicacionRegistroRow>> SolicitaRegistroPorConsecutivo(
            string consecutivoRadicado,
            int idUsuarioRadicador,
            string defaultDbAlias)
        {
            var result = await _dapperCrudEngine.GetAllAsync<RotuloRadicacionRegistroRow>(
                new QueryOptions
                {
                    TableName = "ra_rad_estados_modulo_radicacion",
                    RawSelect = string.Join(", ", new[]
                    {
                        "ra_rad_estados_modulo_radicacion.id_estado_radicado AS IdEstadoRadicado",
                        "ra_rad_estados_modulo_radicacion.id_radicado AS IdRadicado",
                        "COALESCE(ra_rad_estados_modulo_radicacion.consecutivo_radicado, '') AS ConsecutivoRadicado",
                        "ra_rad_estados_modulo_radicacion.id_usuario_radicado AS IdUsuarioRadicador",
                        "ra_rad_estados_modulo_radicacion.system_plantilla_radicado_id_Plantilla AS IdPlantilla",
                        "COALESCE(spr.Nombre_Plantilla_Radicado, '') AS NombrePlantillaRadicado"
                    }),
                    Joins =
                    [
                        "INNER JOIN system_plantilla_radicado AS spr ON spr.id_Plantilla = ra_rad_estados_modulo_radicacion.system_plantilla_radicado_id_Plantilla"
                    ],
                    RawConditions =
                    [
                        "WHERE ra_rad_estados_modulo_radicacion.consecutivo_radicado = @consecutivoRadicado",
                        "AND ra_rad_estados_modulo_radicacion.id_usuario_radicado = @idUsuarioRadicador"
                    ],
                    RawParameters = new Dictionary<string, object>
                    {
                        ["consecutivoRadicado"] = consecutivoRadicado,
                        ["idUsuarioRadicador"] = idUsuarioRadicador
                    },
                    OrderByFields =
                    [
                        new OrderByField
                        {
                            Column = "ra_rad_estados_modulo_radicacion.id_estado_radicado",
                            Direction = "DESC"
                        }
                    ],
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                });

            if (!result.Success || result.Data == null)
            {
                return Failure<RotuloRadicacionRegistroRow>(
                    "RADICACION_ROTULO_REPOSITORY_ERROR",
                    result.Message,
                    "consecutivoRadicado");
            }

            var row = result.Data.FirstOrDefault();
            return row == null
                ? Failure<RotuloRadicacionRegistroRow>(
                    "RADICACION_ROTULO_NOT_FOUND",
                    "Registro no encontrado",
                    "consecutivoRadicado")
                : Success(row);
        }

        private async Task<AppResponses<RotuloRadicacionRegistroRow>> SolicitaRegistroGeneralPorConsecutivo(
            string consecutivoRadicado,
            string defaultDbAlias)
        {
            var result = await _dapperCrudEngine.GetAllAsync<RotuloRadicacionRegistroGeneralRow>(
                new QueryOptions
                {
                    TableName = "ra_registro_general_radicacion",
                    RawSelect = string.Join(", ", new[]
                    {
                        "Consecutivo_Rad AS ConsecutivoRadicado",
                        "Consecutivo_CodBarra AS CodigoBarras",
                        "Nombre_plantilla_radicado AS NombrePlantillaRadicado"
                    }),
                    Filters = new Dictionary<string, object>
                    {
                        ["Consecutivo_Rad"] = consecutivoRadicado
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                });

            if (!result.Success || result.Data == null)
            {
                return Failure<RotuloRadicacionRegistroRow>(
                    "RADICACION_ROTULO_REPOSITORY_ERROR",
                    result.Message,
                    "consecutivoRadicado");
            }

            var row = result.Data.FirstOrDefault();
            if (row == null || string.IsNullOrWhiteSpace(row.NombrePlantillaRadicado))
            {
                return Failure<RotuloRadicacionRegistroRow>(
                    "RADICACION_ROTULO_NOT_FOUND",
                    "Registro general no encontrado",
                    "consecutivoRadicado");
            }

            var nombrePlantilla = RadicacionDynamicIdentifierValidator.Resolve(
                row.NombrePlantillaRadicado,
                "NombrePlantillaRadicado");
            var idPlantilla = await SolicitaIdPlantillaPorNombre(nombrePlantilla, defaultDbAlias);
            if (!idPlantilla.success || idPlantilla.data <= 0)
            {
                return Failure<RotuloRadicacionRegistroRow>(
                    "RADICACION_ROTULO_TEMPLATE_NOT_FOUND",
                    "Plantilla no encontrada desde registro general",
                    "NombrePlantillaRadicado",
                    "No existe plantilla de impresion configurada para este tipo de radicado.");
            }

            return Success(new RotuloRadicacionRegistroRow
            {
                IdEstadoRadicado = 0,
                IdRadicado = null,
                ConsecutivoRadicado = row.ConsecutivoRadicado ?? consecutivoRadicado,
                CodigoBarras = row.CodigoBarras,
                IdUsuarioRadicador = 0,
                IdPlantilla = idPlantilla.data,
                NombrePlantillaRadicado = nombrePlantilla
            });
        }

        private async Task<AppResponses<int>> SolicitaIdPlantillaPorNombre(
            string nombrePlantilla,
            string defaultDbAlias)
        {
            var result = await _dapperCrudEngine.GetAllAsync<RotuloRadicacionPlantillaIdRow>(
                new QueryOptions
                {
                    TableName = "system_plantilla_radicado",
                    Columns = ["id_Plantilla AS IdPlantilla"],
                    Filters = new Dictionary<string, object>
                    {
                        ["Nombre_Plantilla_Radicado"] = nombrePlantilla
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                });

            if (!result.Success || result.Data == null)
            {
                return Failure<int>(
                    "RADICACION_ROTULO_TEMPLATE_ERROR",
                    result.Message,
                    "NombrePlantillaRadicado");
            }

            return Success(result.Data.FirstOrDefault()?.IdPlantilla ?? 0);
        }

        private async Task<AppResponses<List<PlantillaImpresionRadicacion>>> SolicitaPlantillaImpresion(
            int idPlantilla,
            string defaultDbAlias)
        {
            var result = await _dapperCrudEngine.GetAllAsync<PlantillaImpresionRadicacion>(
                new QueryOptions
                {
                    TableName = "plantilla_impresion_radicacion",
                    RawSelect = string.Join(", ", new[]
                    {
                        "System_Plantilla_Radicado_id_Plantilla AS SystemPlantillaRadicadoIdPlantilla",
                        "Campo_Plantilla AS CampoPlantilla",
                        "Orden_Campo AS OrdenCampo",
                        "Tipo_Letra AS TipoLetra",
                        "Tamano_Letra AS TamanoLetra",
                        "Eje_X AS EjeX",
                        "Eje_Y AS EjeY",
                        "Max_Numero_Caract AS MaxNumeroCaracteres",
                        "Estado_Campo AS EstadoCampo"
                    }),
                    Filters = new Dictionary<string, object>
                    {
                        ["System_Plantilla_Radicado_id_Plantilla"] = idPlantilla,
                        ["Estado_Campo"] = 1
                    },
                    OrderByFields =
                    [
                        new OrderByField
                        {
                            Column = "Orden_Campo",
                            Direction = "ASC"
                        }
                    ],
                    DefaultAlias = defaultDbAlias
                });

            if (!result.Success || result.Data == null)
            {
                return Failure<List<PlantillaImpresionRadicacion>>(
                    "RADICACION_ROTULO_TEMPLATE_ERROR",
                    result.Message,
                    "IdPlantilla");
            }

            return Success(result.Data.ToList());
        }

        private async Task<AppResponses<RotuloRadicacionDynamicValueRow?>> SolicitaValoresDinamicos(
            string nombrePlantilla,
            string consecutivoRadicado,
            IReadOnlyList<PlantillaImpresionRadicacion> campos,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(consecutivoRadicado))
            {
                return Failure<RotuloRadicacionDynamicValueRow?>(
                    "RADICACION_ROTULO_VALIDATION",
                    "Consecutivo radicado requerido",
                    "ConsecutivoRadicado");
            }

            var selects = campos
                .Select((campo, index) => $"{campo.CampoPlantilla} AS Campo{index:00}")
                .ToList();
            if (selects.Count == 0)
            {
                return Success<RotuloRadicacionDynamicValueRow?>(new RotuloRadicacionDynamicValueRow());
            }

            var result = await _dapperCrudEngine.GetAllAsync<RotuloRadicacionDynamicValueRow>(
                new QueryOptions
                {
                    TableName = nombrePlantilla,
                    RawSelect = string.Join(", ", selects),
                    Filters = new Dictionary<string, object>
                    {
                        ["Consecutivo_Rad"] = consecutivoRadicado
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                });

            if (!result.Success)
            {
                return Failure<RotuloRadicacionDynamicValueRow?>(
                    "RADICACION_ROTULO_DYNAMIC_DATA_ERROR",
                    result.Message,
                    "NombrePlantillaRadicado");
            }

            return Success<RotuloRadicacionDynamicValueRow?>(result.Data?.FirstOrDefault() ?? new RotuloRadicacionDynamicValueRow());
        }

        private static bool IsNombreEmpresa(string? campoPlantilla)
        {
            return string.Equals(campoPlantilla, "NOMBRE_EMPRESA", StringComparison.OrdinalIgnoreCase);
        }

        private static string ResolveCampoValor(
            string campoPlantilla,
            RotuloRadicacionDynamicValueRow? row,
            IReadOnlyDictionary<string, int> dynamicIndex,
            IReadOnlyDictionary<string, string> specialValues)
        {
            if (specialValues.TryGetValue(campoPlantilla, out var specialValue))
            {
                return specialValue;
            }

            return dynamicIndex.TryGetValue(campoPlantilla, out var index)
                ? row?.Get(index) ?? string.Empty
                : string.Empty;
        }

        private static AppResponses<T> Success<T>(T data) => new()
        {
            success = true,
            message = "OK",
            data = data,
            errors = []
        };

        private static AppResponses<RotuloRadicacionData> Failure(
            string code,
            string message,
            string field,
            string? userMessage = null,
            string type = "Validation")
        {
            return Failure<RotuloRadicacionData>(code, message, field, userMessage, type);
        }

        private static AppResponses<T> Failure<T>(
            string code,
            string message,
            string field,
            string? userMessage = null,
            string type = "Validation") => new()
            {
                success = false,
                message = message,
                data = default!,
                errors =
                [
                    new AppError
                    {
                        Type = type,
                        Code = code,
                        Field = field,
                        Message = "Error sanitizado",
                        UserMessage = userMessage ?? message
                    }
                ]
            };
    }
}
