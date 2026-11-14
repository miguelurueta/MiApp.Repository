using System.Text.RegularExpressions;
using MiApp.Repository.Repositorio.DataAccess;
using MiApp.Repository.Repositorio.Radicador.ResolucionDocumental;
using MiApp.Models.Models.Radicacion.ConsultaPrevia;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Query
{
    public interface IConsultaPreviaRadicadoRepository
    {
        /// <summary>Consulta resultados y total con una única fuente documental y predicados equivalentes.</summary>
        /// <param name="query">Plan interno normalizado con la plantilla o identidad resuelta y campos permitidos.</param>
        /// <param name="defaultDbAlias">Alias obtenido del contexto autenticado, nunca del request documental.</param>
        /// <param name="requestId">Correlación del caso de uso; no se usa para construir SQL.</param>
        /// <param name="cancellationToken">Cancelación antes, después y entre las lecturas; el motor legado no interrumpe SQL ya enviado.</param>
        /// <returns>Filas normalizadas y total del mismo alcance acreditado; cancelación y fallos de diagnóstico se propagan.</returns>
        Task<ConsultaPreviaRadicadoQueryResult> QueryRadicadosAsync(
            ConsultaPreviaRadicadoQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        /// <summary>Proyecta el detalle desde la identidad persistida acreditada sin requerir un listado previo.</summary>
        /// <param name="query">Plan interno normalizado con la plantilla o identidad resuelta y campos permitidos.</param>
        /// <param name="defaultDbAlias">Alias obtenido del contexto autenticado, nunca del request documental.</param>
        /// <param name="requestId">Correlación del caso de uso; no se usa para construir SQL.</param>
        /// <param name="cancellationToken">Cancelación antes, después y entre las lecturas; el motor legado no interrumpe SQL ya enviado.</param>
        /// <returns>Detalle acreditado o ausencia explícita, sin seleccionar arbitrariamente identidades ambiguas.</returns>
        Task<ConsultaPreviaRadicadoDetalleResult> GetDetalleRadicadoAsync(
            ConsultaPreviaRadicadoDetalleQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);
    }

    public sealed class ConsultaPreviaRadicadoRepository : IConsultaPreviaRadicadoRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly IFuenteDocumentalConsultaPreviaRepository? _fuente;

        /// <summary>Compone lectura normalizada y acreditación de fuente, conservando las llamadas existentes sin alterar el contrato HTTP.</summary>
        /// <param name="dapperCrudEngine">Motor existente para consultas parametrizadas.</param>
        /// <param name="fuente">Validador de fuente y columnas; se construye con las dependencias ya registradas durante la transición si no está registrado.</param>
        /// <param name="fabrica">Fábrica autenticada ya existente en la composición previa.</param>
        /// <param name="resolucion">Capacidad documental de SCRUM-491 que acredita tabla e identidad.</param>
        public ConsultaPreviaRadicadoRepository(IDapperCrudEngine dapperCrudEngine,
            IFuenteDocumentalConsultaPreviaRepository? fuente = null, IDbConnectionFactory? fabrica = null,
            IResolucionDocumentoRadicacionRepository? resolucion = null)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _fuente = fuente ?? (fabrica is not null && resolucion is not null
                ? new FuenteDocumentalConsultaPreviaRepository(fabrica, resolucion) : null);
        }

        /// <summary>Consulta resultados y total con una única fuente documental y predicados equivalentes.</summary>
        /// <param name="query">Plan interno normalizado con la plantilla o identidad resuelta y campos permitidos.</param>
        /// <param name="defaultDbAlias">Alias obtenido del contexto autenticado, nunca del request documental.</param>
        /// <param name="requestId">Correlación del caso de uso; no se usa para construir SQL.</param>
        /// <param name="cancellationToken">Cancelación antes, después y entre las lecturas; el motor legado no interrumpe SQL ya enviado.</param>
        /// <returns>Filas normalizadas y total del mismo alcance acreditado; cancelación y fallos de diagnóstico se propagan.</returns>
        public async Task<ConsultaPreviaRadicadoQueryResult> QueryRadicadosAsync(
            ConsultaPreviaRadicadoQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(query);
            cancellationToken.ThrowIfCancellationRequested();
            var diagnostico = new DatabaseOperationDiagnostics();
            try
            {
                var fuente = ObtenerFuenteConsultaPrevia(diagnostico);
                var plantilla = await fuente.AcreditarPlantillaConsultaPreviaAsync(query.IdPlantilla, query.Tipo,
                    defaultDbAlias, query.PlantillaResuelta, query.AliasResuelto, diagnostico, cancellationToken);
                var columnas = query.CamposPermitidos.Where(c => c.Visible && c.Consultable && c.NombreCanonico != "acciones").Select(c => c.Columna)
                    .Concat(query.SearchFields.Select(c => c.Columna)).Concat(query.Filtros.Select(c => c.Columna))
                    .Concat(new[] { query.Sort.Columna, "r.id_Radicado", "r.Consecutivo_Rad", "r.System_Plantilla_Radicado_id_Plantilla",
                        "r.Consecutivo_CodBarra", "r.Estado_Radicado", "r.id_Expediente" });
                await fuente.ValidarColumnasConsultaPreviaAsync(plantilla.Tabla, columnas, defaultDbAlias, diagnostico, cancellationToken);


                var where = ConstruirCondicionesConsultaPrevia(query, out var parameters);
                    var options = new QueryOptions
                    {
                        TableName = plantilla.Tabla + " AS r",
                        RawSelect = ConstruirProyeccionConsultaPrevia(query.CamposPermitidos),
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
                        EnableAudit = false,
                        DefaultAlias = defaultDbAlias
                    };

                    var result = await _dapperCrudEngine.GetAllAsync<object>(options);
                    if (result == null || !result.Success)
                    {
                        diagnostico.Capture("read-consulta-previa-query", result?.Cause);
                        throw new DatabaseOperationDiagnosticException(diagnostico);
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    var countOptions = new QueryOptions
                    {
                        TableName = plantilla.Tabla + " AS r",
                        RawSelect = "COUNT(1) AS Total",
                        SubQuery = where,
                        RawParameters = new Dictionary<string, object>(parameters),
                        EnableAudit = false,
                        DefaultAlias = defaultDbAlias
                    };

                    var countResult = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoCountRow>(countOptions);
                    if (countResult == null || !countResult.Success)
                    {
                        diagnostico.Capture("read-consulta-previa-count", countResult?.Cause);
                        throw new DatabaseOperationDiagnosticException(diagnostico);
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    return new ConsultaPreviaRadicadoQueryResult
                    {
                        Rows = NormalizeRows(result.Data, query.IdPlantilla, query.Tipo),
                        Total = countResult.Data?.FirstOrDefault()?.Total ?? 0
                    };
            }
            catch (OperationCanceledException) { throw; }
            catch (DatabaseOperationDiagnosticException) { throw; }
            catch (Exception causa)
            {
                diagnostico.Capture("read-consulta-previa-query", causa);
                throw new DatabaseOperationDiagnosticException(diagnostico);
            }
        }

        /// <summary>Proyecta el detalle desde la identidad persistida acreditada sin requerir un listado previo.</summary>
        /// <param name="query">Plan interno normalizado con la plantilla o identidad resuelta y campos permitidos.</param>
        /// <param name="defaultDbAlias">Alias obtenido del contexto autenticado, nunca del request documental.</param>
        /// <param name="requestId">Correlación del caso de uso; no se usa para construir SQL.</param>
        /// <param name="cancellationToken">Cancelación antes, después y entre las lecturas; el motor legado no interrumpe SQL ya enviado.</param>
        /// <returns>Detalle acreditado o ausencia explícita, sin seleccionar arbitrariamente identidades ambiguas.</returns>
        public async Task<ConsultaPreviaRadicadoDetalleResult> GetDetalleRadicadoAsync(
            ConsultaPreviaRadicadoDetalleQuery query,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(query);
            cancellationToken.ThrowIfCancellationRequested();
            var diagnostico = new DatabaseOperationDiagnostics();
            try
            {
                var fuente = ObtenerFuenteConsultaPrevia(diagnostico);
                var identidad = await fuente.AcreditarIdentidadConsultaPreviaAsync(query, defaultDbAlias, diagnostico, cancellationToken);
                await fuente.ValidarColumnasConsultaPreviaAsync(identidad.Tabla,
                    query.CamposPermitidos.Where(c => c.Visible && c.Consultable).Select(c => c.Columna)
                        .Concat(new[] { "r.id_Radicado", "r.Consecutivo_Rad", "r.System_Plantilla_Radicado_id_Plantilla",
                            "r.Consecutivo_CodBarra", "r.Estado_Radicado", "r.id_Expediente" }),
                    defaultDbAlias, diagnostico, cancellationToken);


            var options = new QueryOptions
            {
                TableName = identidad.Tabla + " AS r",
                RawSelect = ConstruirProyeccionDetalleConsultaPrevia(query.CamposPermitidos),
                SubQuery = "WHERE r.System_Plantilla_Radicado_id_Plantilla = @idPlantilla AND r.id_Radicado = @idDocumento AND r.Consecutivo_Rad = @radicado",
                RawParameters = new Dictionary<string, object>
                {
                    ["idPlantilla"] = query.IdPlantilla,
                    ["idDocumento"] = identidad.IdDocumento,
                    ["radicado"] = query.Radicado
                },
                Limit = 2,
                EnableAudit = false,
                DefaultAlias = defaultDbAlias
            };

            var result = await _dapperCrudEngine.GetAllAsync<object>(options);
            if (result == null || !result.Success)
            {
                diagnostico.Capture("read-consulta-previa-detail", result?.Cause);
                throw new DatabaseOperationDiagnosticException(diagnostico);
            }

            cancellationToken.ThrowIfCancellationRequested();
            var encontrados = result.Data?.Take(2).ToArray() ?? [];
            if (encontrados.Length > 1)
            {
                diagnostico.Capture("consulta-previa-documental-ReferenciaAmbigua", null);
                throw new DatabaseOperationDiagnosticException(diagnostico);
            }
            var row = NormalizeDictionary(encontrados.FirstOrDefault());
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
            catch (OperationCanceledException) { throw; }
            catch (DatabaseOperationDiagnosticException) { throw; }
            catch (Exception causa)
            {
                diagnostico.Capture("read-consulta-previa-detail", causa);
                throw new DatabaseOperationDiagnosticException(diagnostico);
            }
        }

        /// <summary>Construye las columnas de salida visibles y consultables conservando sus alias canónicos.</summary>
        /// <param name="campos">Whitelist del servidor aplicable a la tabla resuelta.</param>
        /// <returns>Proyección SQL con expresiones y alias controlados.</returns>
        private static string ConstruirProyeccionConsultaPrevia(IReadOnlyList<ConsultaPreviaRadicadoCampoPermitido> campos)
        {
            var selects = new List<string>
            {
                "r.id_Radicado AS idRadicado",
                "r.Consecutivo_Rad AS radicado",
                "r.System_Plantilla_Radicado_id_Plantilla AS idPlantilla",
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

                ValidarAliasProyeccionConsultaPrevia(campo.NombreCanonico);
                selects.Add($"{expression} AS {campo.NombreCanonico}");
            }

            return string.Join(", ", selects.Distinct(StringComparer.OrdinalIgnoreCase));
        }

        /// <summary>Construye la proyección vertical de campos visibles desde la tabla documental acreditada.</summary>
        /// <param name="campos">Campos permitidos de estructura sin columnas ocultas.</param>
        /// <returns>Proyección física/canónica segura del detalle.</returns>
        private static string ConstruirProyeccionDetalleConsultaPrevia(IReadOnlyList<ConsultaPreviaRadicadoCampoPermitido> campos)
        {
            var selects = new List<string>
            {
                "r.id_Radicado AS idRadicado",
                "r.Consecutivo_Rad AS radicado",
                "r.System_Plantilla_Radicado_id_Plantilla AS idPlantilla",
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

                ValidarAliasProyeccionConsultaPrevia(campo.NombreCanonico);
                selects.Add($"{campo.Columna} AS {campo.NombreCanonico}");
            }

            return string.Join(", ", selects.Distinct(StringComparer.OrdinalIgnoreCase));
        }

        /// <summary>Compone el predicado común de resultados y COUNT sin interpretar modalidad como dirección.</summary>
        /// <param name="query">Filtros y búsqueda normalizados por la política de campos.</param>
        /// <param name="parameters">Parámetros de valores reutilizados en ambas lecturas.</param>
        /// <returns>Cláusula WHERE de plantilla, búsqueda y filtros autorizados.</returns>
        private static string ConstruirCondicionesConsultaPrevia(
            ConsultaPreviaRadicadoQuery query,
            out Dictionary<string, object> parameters)
        {
            parameters = new Dictionary<string, object>
            {
                ["idPlantilla"] = query.IdPlantilla
            };

            var conditions = new List<string>
            {
                "r.System_Plantilla_Radicado_id_Plantilla = @idPlantilla"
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

                if (filtro.ValoresEquivalentes.Count > 0)
                {
                    if (filtro.Operador != "equals") throw new InvalidOperationException("El plan de selección no admite otro operador.");
                    var nombres = new List<string>();
                    for (var opcion = 0; opcion < filtro.ValoresEquivalentes.Count; opcion++)
                    {
                        var nombre = $"{baseName}Seleccion{opcion}";
                        nombres.Add("@" + nombre);
                        parameters[nombre] = filtro.ValoresEquivalentes[opcion];
                    }
                    conditions.Add($"LTRIM(RTRIM(CAST({filtro.Columna} AS CHAR))) IN ({string.Join(", ", nombres)})");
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


        /// <summary>Obtiene la capacidad requerida y rechaza una composición incompleta sin tabla fija de respaldo.</summary>
        /// <param name="diagnostico">Captura de rechazo de contexto para el llamador.</param>
        /// <returns>Capacidad de acreditación disponible o fallo interno controlado.</returns>
        private IFuenteDocumentalConsultaPreviaRepository ObtenerFuenteConsultaPrevia(DatabaseOperationDiagnostics diagnostico)
        {
            if (_fuente is not null) return _fuente;
            diagnostico.Capture("consulta-previa-documental-ContextoInvalido", null);
            throw new DatabaseOperationDiagnosticException(diagnostico);
        }

        /// <summary>Impide que un alias de salida incorpore expresiones o instrucciones SQL.</summary>
        /// <param name="nombreCanonico">Identificador canónico generado por la política de campos del servidor.</param>
        private static void ValidarAliasProyeccionConsultaPrevia(string nombreCanonico)
        {
            if (!Regex.IsMatch(nombreCanonico ?? string.Empty, "^[A-Za-z_][A-Za-z0-9_]{0,99}$", RegexOptions.CultureInvariant))
                throw new ArgumentException("El alias de proyección no es un identificador permitido.", nameof(nombreCanonico));
        }

        private sealed class ConsultaPreviaRadicadoCountRow
        {
            public int Total { get; set; }
        }
    }
}
