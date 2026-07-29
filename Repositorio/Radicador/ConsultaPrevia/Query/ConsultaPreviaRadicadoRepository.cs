using MiApp.Models.Models.Radicacion.ConsultaPrevia;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Query
{
    public interface IConsultaPreviaRadicadoRepository
    {
        Task<ConsultaPreviaRadicadoQueryResult> QueryRadicadosAsync(
            ConsultaPreviaRadicadoQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        Task<ConsultaPreviaRadicadoDetalleResult> GetDetalleRadicadoAsync(
            ConsultaPreviaRadicadoDetalleQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);
    }

    public sealed class ConsultaPreviaRadicadoRepository : IConsultaPreviaRadicadoRepository
    {
        private const string TableName = "rad_gestion AS r";
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public ConsultaPreviaRadicadoRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<ConsultaPreviaRadicadoQueryResult> QueryRadicadosAsync(
            ConsultaPreviaRadicadoQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(query);
            cancellationToken.ThrowIfCancellationRequested();

            var where = BuildWhere(query, out var parameters);
            var options = new QueryOptions
            {
                TableName = TableName,
                RawSelect = BuildProjection(query.CamposPermitidos),
                SubQuery = where,
                RawParameters = parameters,
                OrderByFields =
                [
                    new OrderByField
                    {
                        Column = query.Sort.Columna,
                        Direction = query.Sort.Direction
                    }
                ],
                Limit = query.PageSize,
                Offset = (query.Page - 1) * query.PageSize,
                DefaultAlias = defaultDbAlias
            };

            var result = await _dapperCrudEngine.GetAllAsync<object>(options);
            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? result?.Message ?? "No fue posible consultar radicados.");
            }

            var countOptions = new QueryOptions
            {
                TableName = TableName,
                RawSelect = "COUNT(1) AS Total",
                SubQuery = where,
                RawParameters = new Dictionary<string, object>(parameters),
                DefaultAlias = defaultDbAlias
            };

            var countResult = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoCountRow>(countOptions);
            if (countResult == null || !countResult.Success)
            {
                throw new InvalidOperationException(countResult?.ErrorMessage ?? countResult?.Message ?? "No fue posible consultar el total de radicados.");
            }

            return new ConsultaPreviaRadicadoQueryResult
            {
                Rows = NormalizeRows(result.Data, query.IdPlantilla, query.Tipo),
                Total = countResult.Data?.FirstOrDefault()?.Total ?? 0
            };
        }

        public async Task<ConsultaPreviaRadicadoDetalleResult> GetDetalleRadicadoAsync(
            ConsultaPreviaRadicadoDetalleQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(query);
            cancellationToken.ThrowIfCancellationRequested();

            var options = new QueryOptions
            {
                TableName = TableName,
                RawSelect = BuildDetalleProjection(query.CamposPermitidos),
                SubQuery = "WHERE r.System_Plantilla_Radicado_id_Plantilla = @idPlantilla AND r.Tipo_radicado_plantilla = @tipoCodigo AND r.Consecutivo_Rad = @radicado",
                RawParameters = new Dictionary<string, object>
                {
                    ["idPlantilla"] = query.IdPlantilla,
                    ["tipoCodigo"] = query.Tipo.Equals("saliente", StringComparison.OrdinalIgnoreCase) ? 2 : 1,
                    ["radicado"] = query.Radicado
                },
                Limit = 1,
                DefaultAlias = defaultDbAlias
            };

            var result = await _dapperCrudEngine.GetAllAsync<object>(options);
            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? result?.Message ?? "No fue posible consultar el detalle del radicado.");
            }

            var row = NormalizeDictionary(result.Data?.FirstOrDefault());
            if (row.Count == 0)
            {
                return new ConsultaPreviaRadicadoDetalleResult
                {
                    Found = false,
                    Radicado = query.Radicado,
                    IdPlantilla = query.IdPlantilla,
                    Tipo = query.Tipo,
                    Campos = []
                };
            }

            return BuildDetalleResult(query, row);
        }

        private static string BuildProjection(IReadOnlyList<ConsultaPreviaRadicadoCampoPermitido> campos)
        {
            var selects = new List<string>
            {
                "r.id_Radicado AS idRadicado",
                "r.Consecutivo_Rad AS radicado",
                "r.System_Plantilla_Radicado_id_Plantilla AS idPlantilla",
                "r.TipoRadicado AS tipo",
                "r.Consecutivo_CodBarra AS codigoBarras",
                "r.Estado_Radicado AS idEstadoRadicado",
                "r.id_Expediente AS idExpedienteActual"
            };

            foreach (var campo in campos.Where(c => c.Visible && c.Consultable).OrderBy(c => c.Orden))
            {
                if (string.Equals(campo.NombreCanonico, "acciones", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var expression = campo.Columna;
                if (string.IsNullOrWhiteSpace(expression))
                {
                    continue;
                }

                selects.Add($"{expression} AS {campo.NombreCanonico}");
            }

            return string.Join(", ", selects.Distinct(StringComparer.OrdinalIgnoreCase));
        }

        private static string BuildDetalleProjection(IReadOnlyList<ConsultaPreviaRadicadoCampoPermitido> campos)
        {
            var selects = new List<string>
            {
                "r.id_Radicado AS idRadicado",
                "r.Consecutivo_Rad AS radicado",
                "r.System_Plantilla_Radicado_id_Plantilla AS idPlantilla",
                "r.TipoRadicado AS tipo",
                "r.Consecutivo_CodBarra AS codigoBarras",
                "r.Estado_Radicado AS idEstadoRadicado",
                "r.id_Expediente AS idExpedienteActual"
            };

            foreach (var campo in campos.Where(c => c.Visible && c.Consultable).OrderBy(c => c.Orden))
            {
                if (string.IsNullOrWhiteSpace(campo.Columna))
                {
                    continue;
                }

                selects.Add($"{campo.Columna} AS {campo.NombreCanonico}");
            }

            return string.Join(", ", selects.Distinct(StringComparer.OrdinalIgnoreCase));
        }

        private static string BuildWhere(
            ConsultaPreviaRadicadoQuery query,
            out Dictionary<string, object> parameters)
        {
            parameters = new Dictionary<string, object>
            {
                ["idPlantilla"] = query.IdPlantilla,
                ["tipoCodigo"] = query.Tipo.Equals("saliente", StringComparison.OrdinalIgnoreCase) ? 2 : 1
            };

            var conditions = new List<string>
            {
                "r.System_Plantilla_Radicado_id_Plantilla = @idPlantilla",
                "r.Tipo_radicado_plantilla = @tipoCodigo"
            };

            if (!string.IsNullOrWhiteSpace(query.Search) && query.SearchFields.Count > 0)
            {
                parameters["search"] = $"%{query.Search}%";
                conditions.Add("(" + string.Join(" OR ", query.SearchFields.Select(c => $"{c.Columna} LIKE @search")) + ")");
            }

            for (var index = 0; index < query.Filtros.Count; index++)
            {
                var filtro = query.Filtros[index];
                var baseName = $"f{index}";
                if (filtro.Operador == "range")
                {
                    conditions.Add($"{filtro.Columna} >= @{baseName}Desde AND {filtro.Columna} <= @{baseName}Hasta");
                    parameters[$"{baseName}Desde"] = filtro.ValorDesde!;
                    parameters[$"{baseName}Hasta"] = filtro.ValorHasta!;
                    continue;
                }

                if (filtro.Operador == "equals")
                {
                    conditions.Add($"{filtro.Columna} = @{baseName}");
                    parameters[baseName] = filtro.Valor!;
                    continue;
                }

                conditions.Add($"{filtro.Columna} LIKE @{baseName}");
                parameters[baseName] = $"%{filtro.Valor}%";
            }

            return "WHERE " + string.Join(" AND ", conditions);
        }

        private static IReadOnlyList<ConsultaPreviaRadicadoRowModel> NormalizeRows(
            IEnumerable<object>? rows,
            long idPlantilla,
            string tipo)
        {
            return rows?
                .Select(row => NormalizeRow(row, idPlantilla, tipo))
                .ToArray() ?? [];
        }

        private static ConsultaPreviaRadicadoRowModel NormalizeRow(object row, long idPlantilla, string tipo)
        {
            var values = NormalizeDictionary(row);

            values["idPlantilla"] = idPlantilla;
            values["tipo"] = tipo;
            values.TryAdd("acciones", null);

            var id = values.TryGetValue("idRadicado", out var idRadicado) ? Convert.ToString(idRadicado) : null;
            if (string.IsNullOrWhiteSpace(id) && values.TryGetValue("radicado", out var radicado))
            {
                id = Convert.ToString(radicado);
            }

            return new ConsultaPreviaRadicadoRowModel
            {
                Id = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id!,
                Values = values,
                Meta = new Dictionary<string, object?>
                {
                    ["idPlantilla"] = idPlantilla,
                    ["tipo"] = tipo
                }
            };
        }

        private static ConsultaPreviaRadicadoDetalleResult BuildDetalleResult(
            ConsultaPreviaRadicadoDetalleQuery query,
            Dictionary<string, object?> row)
        {
            var campos = query.CamposPermitidos
                .Where(c => c.Visible && c.Consultable)
                .OrderBy(c => c.Orden)
                .Select(c => new ConsultaPreviaRadicadoDetalleCampoModel
                {
                    NombreCampo = c.NombreCampo,
                    NombreCanonico = c.NombreCanonico,
                    Etiqueta = c.Etiqueta,
                    Valor = row.TryGetValue(c.NombreCanonico, out var value) ? value : null,
                    TipoDato = c.TipoDato,
                    Orden = c.Orden,
                    Visible = true
                })
                .ToArray();

            return new ConsultaPreviaRadicadoDetalleResult
            {
                Found = true,
                Radicado = Convert.ToString(GetValue(row, "radicado")) ?? query.Radicado,
                IdRadicado = TryGetLong(row, "idRadicado"),
                IdPlantilla = query.IdPlantilla,
                Tipo = query.Tipo,
                NombrePlantilla = $"Plantilla {query.IdPlantilla}",
                CodigoBarras = Convert.ToString(GetValue(row, "codigoBarras")),
                IdExpedienteActual = TryGetLong(row, "idExpedienteActual"),
                IdEstadoRadicado = TryGetLong(row, "idEstadoRadicado"),
                IdTarea = null,
                Campos = campos
            };
        }

        private static Dictionary<string, object?> NormalizeDictionary(object? row)
        {
            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            if (row is IDictionary<string, object> dictionary)
            {
                foreach (var pair in dictionary)
                {
                    if (!string.IsNullOrWhiteSpace(pair.Key))
                    {
                        values[pair.Key.Trim()] = pair.Value;
                    }
                }
            }

            return values;
        }

        private static object? GetValue(Dictionary<string, object?> row, string key)
        {
            return row.TryGetValue(key, out var value) ? value : null;
        }

        private static long? TryGetLong(Dictionary<string, object?> row, string key)
        {
            var value = GetValue(row, key);
            return long.TryParse(Convert.ToString(value), out var parsed) ? parsed : null;
        }

        private sealed class ConsultaPreviaRadicadoCountRow
        {
            public int Total { get; set; }
        }
    }
}
