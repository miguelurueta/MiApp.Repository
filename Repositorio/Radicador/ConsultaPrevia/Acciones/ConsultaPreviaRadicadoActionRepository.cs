using Dapper;
using MiApp.Models.Models.Radicacion.ConsultaPrevia;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Acciones
{
    public interface IConsultaPreviaRadicadoActionRepository
    {
        Task<ConsultaPreviaRadicadoRelacionRadicadoModel?> GetRadicadoAsync(
            string radicado,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        Task<bool> RadicadoExistsAsync(
            string radicado,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        Task<ConsultaPreviaRadicadoReferenciasEspecialesOrigenModel?> GetReferenciasEspecialesOrigenAsync(
            string radicado,
            long idPlantilla,
            string tipo,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        Task<bool> TerceroExternoExistsAsync(
            long idTerceroExterno,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        Task<ConsultaPreviaRadicadoRelacionResult> AnexarExpedienteAsync(
            ConsultaPreviaRadicadoAnexarExpedienteCommand command,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);

        Task<ConsultaPreviaRadicadoRelacionResult> RelacionarRadicadosAsync(
            ConsultaPreviaRadicadoRelacionCommand command,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken);
    }

    public sealed class ConsultaPreviaRadicadoActionRepository : IConsultaPreviaRadicadoActionRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public ConsultaPreviaRadicadoActionRepository(
            IDapperCrudEngine dapperCrudEngine,
            IDbConnectionFactory dbConnectionFactory)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<ConsultaPreviaRadicadoRelacionRadicadoModel?> GetRadicadoAsync(
            string radicado,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoRelacionRadicadoModel>(
                new QueryOptions
                {
                    TableName = "rad_gestion AS r",
                    RawSelect = string.Join(", ", new[]
                    {
                        "1 AS Found",
                        "r.id_Radicado AS IdRadicado",
                        "r.System_Plantilla_Radicado_id_Plantilla AS IdPlantilla",
                        "r.Consecutivo_Rad AS Radicado",
                        "NULLIF(r.id_Expediente, 0) AS IdExpediente",
                        "COALESCE(NULLIF(r.Expediente, ''), CAST(NULLIF(r.id_Expediente, 0) AS CHAR)) AS CodigoExpediente",
                        "r.Tipo_radicado_plantilla AS TipoRadicadoPlantilla"
                    }),
                    SubQuery = "WHERE r.Consecutivo_Rad = @radicado",
                    RawParameters = new Dictionary<string, object>
                    {
                        ["radicado"] = radicado
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? result?.Message ?? "No fue posible consultar el radicado.");
            }

            return result.Data?.FirstOrDefault();
        }

        public async Task<bool> RadicadoExistsAsync(
            string radicado,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            return await GetRadicadoAsync(radicado, defaultDbAlias, requestId, cancellationToken) != null;
        }

        public async Task<ConsultaPreviaRadicadoReferenciasEspecialesOrigenModel?> GetReferenciasEspecialesOrigenAsync(
            string radicado,
            long idPlantilla,
            string tipo,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoReferenciasEspecialesOrigenModel>(
                new QueryOptions
                {
                    TableName = "rad_gestion AS r",
                    RawSelect = string.Join(", ", new[]
                    {
                        "NULLIF(r.Destinatario_Externo_id_Dest_Ext, 0) AS IdTerceroExterno",
                        "NULLIF(r.Remit_Dest_Interno_id_Remit_Dest_Int, 0) AS IdRemitenteInterno"
                    }),
                    SubQuery = "WHERE r.System_Plantilla_Radicado_id_Plantilla = @idPlantilla AND r.Tipo_radicado_plantilla = @tipoCodigo AND r.Consecutivo_Rad = @radicado",
                    RawParameters = new Dictionary<string, object>
                    {
                        ["idPlantilla"] = idPlantilla,
                        ["tipoCodigo"] = tipo.Equals("saliente", StringComparison.OrdinalIgnoreCase) ? 2 : 1,
                        ["radicado"] = radicado
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                });

            cancellationToken.ThrowIfCancellationRequested();

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? result?.Message ?? "No fue posible consultar las referencias especiales del radicado.");
            }

            return result.Data?.FirstOrDefault();
        }

        public async Task<bool> TerceroExternoExistsAsync(
            long idTerceroExterno,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoReferenciaExisteRow>(
                new QueryOptions
                {
                    TableName = "destinatario_externo",
                    RawSelect = "1 AS Existe",
                    Filters = new Dictionary<string, object>
                    {
                        ["id_Dest_Ext"] = idTerceroExterno
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                });

            cancellationToken.ThrowIfCancellationRequested();

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? result?.Message ?? "No fue posible validar el tercero externo.");
            }

            return result.Data?.Any() == true;
        }

        public async Task<ConsultaPreviaRadicadoRelacionResult> AnexarExpedienteAsync(
            ConsultaPreviaRadicadoAnexarExpedienteCommand command,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(command);
            cancellationToken.ThrowIfCancellationRequested();

            var destino = string.IsNullOrWhiteSpace(command.RadicadoDestino)
                ? command.RadicadoOrigen
                : command.RadicadoDestino;

            if (!command.Confirmar)
            {
                return new ConsultaPreviaRadicadoRelacionResult
                {
                    Aplicado = false,
                    RequiereConfirmacion = true,
                    TotalRelaciones = await CountExpedienteLinksAsync(destino!, defaultDbAlias, cancellationToken),
                    IdExpediente = command.IdExpediente,
                    CodigoExpediente = command.CodigoExpediente
                };
            }

            using var conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias);
            using var trans = conn.BeginTransaction();
            try
            {
                var rowsRadicado = await conn.ExecuteAsync(
                    @"UPDATE rad_gestion
                      SET id_Expediente = @idExpediente,
                          Expediente = @codigoExpediente
                      WHERE Consecutivo_Rad = @radicado",
                    new
                    {
                        idExpediente = command.IdExpediente,
                        codigoExpediente = command.CodigoExpediente,
                        radicado = destino
                    },
                    trans);

                if (rowsRadicado == 0)
                {
                    throw new InvalidOperationException("Radicado destino no encontrado durante anexo de expediente.");
                }

                var existing = await conn.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(1)
                      FROM ra_relacion_radicado_externo_expediente
                      WHERE RadicadoExterno = @radicado",
                    new { radicado = destino },
                    trans);

                if (existing > 0)
                {
                    await conn.ExecuteAsync(
                        @"UPDATE ra_relacion_radicado_externo_expediente
                          SET expediente_archivo_ID_EXPEDIENTE = @idExpediente,
                              fechaRegistro = NOW()
                          WHERE RadicadoExterno = @radicado",
                        new { idExpediente = command.IdExpediente, radicado = destino },
                        trans);
                }
                else
                {
                    await conn.ExecuteAsync(
                        @"INSERT INTO ra_relacion_radicado_externo_expediente
                          (expediente_archivo_ID_EXPEDIENTE, RadicadoExterno, fechaRegistro)
                          VALUES (@idExpediente, @radicado, NOW())",
                        new { idExpediente = command.IdExpediente, radicado = destino },
                        trans);
                }

                var total = await conn.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(1)
                      FROM ra_relacion_radicado_externo_expediente
                      WHERE RadicadoExterno = @radicado",
                    new { radicado = destino },
                    trans);

                trans.Commit();
                return new ConsultaPreviaRadicadoRelacionResult
                {
                    Aplicado = true,
                    RequiereConfirmacion = false,
                    TotalRelaciones = total,
                    IdExpediente = command.IdExpediente,
                    CodigoExpediente = command.CodigoExpediente
                };
            }
            catch
            {
                try { trans.Rollback(); } catch { }
                throw;
            }
        }

        public async Task<ConsultaPreviaRadicadoRelacionResult> RelacionarRadicadosAsync(
            ConsultaPreviaRadicadoRelacionCommand command,
            string defaultDbAlias,
            string requestId,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(command);
            cancellationToken.ThrowIfCancellationRequested();

            var origen = await GetRadicadoAsync(command.RadicadoOrigen, defaultDbAlias, requestId, cancellationToken)
                ?? throw new InvalidOperationException("Radicado origen no existe.");
            var destino = await GetRadicadoAsync(command.RadicadoDestino!, defaultDbAlias, requestId, cancellationToken)
                ?? throw new InvalidOperationException("Radicado destino no existe.");
            var tableName = ResolveRelacionTable(command.TipoRelacion);
            var duplicate = await CountRelacionAsync(tableName, origen.Radicado, destino.Radicado, defaultDbAlias, cancellationToken) > 0;

            if (!command.Confirmar)
            {
                return new ConsultaPreviaRadicadoRelacionResult
                {
                    Aplicado = false,
                    RequiereConfirmacion = true,
                    DuplicadoEvitado = duplicate,
                    TotalRelaciones = await CountRelacionDestinoAsync(tableName, destino.Radicado, defaultDbAlias, cancellationToken)
                };
            }

            if (duplicate && command.Modo == "agrega")
            {
                return new ConsultaPreviaRadicadoRelacionResult
                {
                    Aplicado = false,
                    RequiereConfirmacion = false,
                    DuplicadoEvitado = true,
                    TotalRelaciones = await CountRelacionDestinoAsync(tableName, destino.Radicado, defaultDbAlias, cancellationToken)
                };
            }

            using var conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias);
            using var trans = conn.BeginTransaction();
            try
            {
                if (command.Modo == "remplaza")
                {
                    var updated = await conn.ExecuteAsync(
                        $@"UPDATE {tableName}
                           SET ID_PLANTILLA_RADICACION_PADRE = @idPlantillaPadre,
                               ID_RADICADO_PLANTILLA_PADRE = @idRadicadoPadre,
                               ID_RADICADO_GENERAL_PADRE = @radicadoPadre
                           WHERE ID_RADICADO_GENERAL_HIJO = @radicadoHijo",
                        BuildRelacionParams(origen, destino),
                        trans);

                    if (updated == 0)
                    {
                        await InsertRelacionAsync(conn, trans, tableName, origen, destino);
                    }
                }
                else
                {
                    await InsertRelacionAsync(conn, trans, tableName, origen, destino);
                }

                var total = await conn.ExecuteScalarAsync<int>(
                    $@"SELECT COUNT(1)
                       FROM {tableName}
                       WHERE ID_RADICADO_GENERAL_HIJO = @radicadoHijo",
                    new { radicadoHijo = destino.Radicado },
                    trans);

                trans.Commit();
                return new ConsultaPreviaRadicadoRelacionResult
                {
                    Aplicado = true,
                    RequiereConfirmacion = false,
                    DuplicadoEvitado = false,
                    TotalRelaciones = total
                };
            }
            catch
            {
                try { trans.Rollback(); } catch { }
                throw;
            }
        }

        private async Task<int> CountExpedienteLinksAsync(string radicado, string defaultDbAlias, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoCountRow>(
                new QueryOptions
                {
                    TableName = "ra_relacion_radicado_externo_expediente",
                    RawSelect = "COUNT(1) AS Total",
                    Filters = new Dictionary<string, object>
                    {
                        ["RadicadoExterno"] = radicado
                    },
                    DefaultAlias = defaultDbAlias
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? result?.Message ?? "No fue posible contar relaciones de expediente.");
            }

            return result.Data?.FirstOrDefault()?.Total ?? 0;
        }

        private async Task<int> CountRelacionAsync(
            string tableName,
            string radicadoOrigen,
            string radicadoDestino,
            string defaultDbAlias,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoCountRow>(
                new QueryOptions
                {
                    TableName = tableName,
                    RawSelect = "COUNT(1) AS Total",
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_RADICADO_GENERAL_PADRE"] = radicadoOrigen,
                        ["ID_RADICADO_GENERAL_HIJO"] = radicadoDestino
                    },
                    DefaultAlias = defaultDbAlias
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? result?.Message ?? "No fue posible contar relacion de radicados.");
            }

            return result.Data?.FirstOrDefault()?.Total ?? 0;
        }

        private async Task<int> CountRelacionDestinoAsync(
            string tableName,
            string radicadoDestino,
            string defaultDbAlias,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoCountRow>(
                new QueryOptions
                {
                    TableName = tableName,
                    RawSelect = "COUNT(1) AS Total",
                    Filters = new Dictionary<string, object>
                    {
                        ["ID_RADICADO_GENERAL_HIJO"] = radicadoDestino
                    },
                    DefaultAlias = defaultDbAlias
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? result?.Message ?? "No fue posible contar relaciones de radicados.");
            }

            return result.Data?.FirstOrDefault()?.Total ?? 0;
        }

        private static Task<int> InsertRelacionAsync(
            System.Data.IDbConnection conn,
            System.Data.IDbTransaction trans,
            string tableName,
            ConsultaPreviaRadicadoRelacionRadicadoModel origen,
            ConsultaPreviaRadicadoRelacionRadicadoModel destino)
        {
            return conn.ExecuteAsync(
                $@"INSERT INTO {tableName}
                  (ID_PLANTILLA_RADICACION_PADRE, ID_RADICADO_PLANTILLA_PADRE, ID_RADICADO_GENERAL_PADRE,
                   ID_PLANTILLA_RADICACION_HIJO, ID_RADICADO_PLANTILLA_HIJO, ID_RADICADO_GENERAL_HIJO)
                  VALUES
                  (@idPlantillaPadre, @idRadicadoPadre, @radicadoPadre,
                   @idPlantillaHijo, @idRadicadoHijo, @radicadoHijo)",
                BuildRelacionParams(origen, destino),
                trans);
        }

        private static object BuildRelacionParams(
            ConsultaPreviaRadicadoRelacionRadicadoModel origen,
            ConsultaPreviaRadicadoRelacionRadicadoModel destino)
        {
            return new
            {
                idPlantillaPadre = origen.IdPlantilla,
                idRadicadoPadre = origen.IdRadicado,
                radicadoPadre = origen.Radicado,
                idPlantillaHijo = destino.IdPlantilla,
                idRadicadoHijo = destino.IdRadicado,
                radicadoHijo = destino.Radicado
            };
        }

        private static string ResolveRelacionTable(string tipoRelacion)
        {
            return tipoRelacion.Equals("respuesta", StringComparison.OrdinalIgnoreCase)
                ? "ra_relacion_radicados_respuestas"
                : "ra_entr_relacion_radicados";
        }

        private sealed class ConsultaPreviaRadicadoCountRow
        {
            public int Total { get; set; }
        }

        private sealed class ConsultaPreviaRadicadoReferenciaExisteRow
        {
            public int Existe { get; set; }
        }
    }
}
