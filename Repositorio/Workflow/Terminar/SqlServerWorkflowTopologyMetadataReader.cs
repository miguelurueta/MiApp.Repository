using Dapper;
using Microsoft.Data.SqlClient;
using MiApp.Models.Models.Workflow.Terminar;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed class SqlServerWorkflowTopologyMetadataReader : IWorkflowTopologyMetadataReader
{
    /// <summary>Comprueba tablas, permisos y contrato de idempotencia de SQL Server antes de permitir la transacción.</summary>
    /// <param name="workflowConnectionString">Conexión interna resuelta desde configuración autorizada.</param>
    /// <param name="topology">Topología que indica si debe protegerse también el contexto inicial manual DA.</param>
    /// <param name="cancellationToken">Cancelación de conexión y metadatos.</param>
    /// <returns>Resultado de comprobaciones estructurales y permisos sin mutar datos de negocio.</returns>
    public async Task<WorkflowTopologyMetadata> ReadAsync(string workflowConnectionString, WorkflowAtomicTopology topology, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(workflowConnectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        var command = new CommandDefinition("""
            SELECT
                CAST(CASE WHEN (SELECT COUNT(*) FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id WHERE s.name=@WorkflowSchema AND t.name IN ('estados_tarea_workflow','inicio_tareas_workflow','wf_log_workflow','workflow_terminaciones_idempotencia')) = 4 THEN 1 ELSE 0 END AS bit) AS WorkflowTablesAreInnoDb,
                CAST(CASE WHEN @Requires=0 OR (EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id WHERE s.name=@RadicacionSchema AND t.name='ra_rad_estados_modulo_radicacion') AND (@RequiresManualContext=0 OR (SELECT COUNT(*) FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id WHERE s.name=@RadicacionSchema AND t.name IN ('tipo_doc_entrante','system_plantilla_radicado','remit_dest_interno','usuario_radicador','permisos_plantilla') AND t.is_memory_optimized=0)=5)) THEN 1 ELSE 0 END AS bit) AS RadicacionTableIsInnoDb,
                CAST(CASE WHEN
                    HAS_PERMS_BY_NAME(QUOTENAME(@WorkflowSchema) + N'.[estados_tarea_workflow]', 'OBJECT', 'UPDATE') = 1
                    AND HAS_PERMS_BY_NAME(QUOTENAME(@WorkflowSchema) + N'.[estados_tarea_workflow]', 'OBJECT', 'INSERT') = 1
                    AND HAS_PERMS_BY_NAME(QUOTENAME(@WorkflowSchema) + N'.[wf_log_workflow]', 'OBJECT', 'INSERT') = 1
                    AND HAS_PERMS_BY_NAME(QUOTENAME(@WorkflowSchema) + N'.[workflow_terminaciones_idempotencia]', 'OBJECT', 'SELECT') = 1
                    AND HAS_PERMS_BY_NAME(QUOTENAME(@WorkflowSchema) + N'.[workflow_terminaciones_idempotencia]', 'OBJECT', 'INSERT') = 1
                    AND HAS_PERMS_BY_NAME(QUOTENAME(@WorkflowSchema) + N'.[workflow_terminaciones_idempotencia]', 'OBJECT', 'UPDATE') = 1
                    AND (@Requires=0 OR HAS_PERMS_BY_NAME(QUOTENAME(@RadicacionSchema) + N'.[ra_rad_estados_modulo_radicacion]', 'OBJECT', 'UPDATE') = 1)
                    THEN 1 ELSE 0 END AS bit) AS HasCrossSchemaWritePrivilege,
                CAST(CASE WHEN
                    (SELECT COUNT(*) FROM sys.columns
                     WHERE object_id=OBJECT_ID(QUOTENAME(@WorkflowSchema) + N'.[workflow_terminaciones_idempotencia]')
                       AND name IN ('id_terminacion_idempotencia','inicio_tareas_workflow_id_tarea','id_usuario_workflow','operacion','client_request_id','payload_hash','estado','id_estado_cerrado','id_tarea_sucesora','id_log_workflow','radicacion_actualizada','codigo_resultado','resultado_canonico','fecha_creacion','fecha_actualizacion','fecha_expiracion')) = 16
                    AND EXISTS
                    (
                        SELECT 1
                        FROM sys.indexes i
                        WHERE i.object_id=OBJECT_ID(QUOTENAME(@WorkflowSchema) + N'.[workflow_terminaciones_idempotencia]')
                          AND i.name=N'UX_wf_terminacion_idempotencia_intencion'
                          AND i.is_unique=1
                          AND (SELECT COUNT(*) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal > 0) = 4
                          AND (SELECT COUNT(*)
                               FROM sys.index_columns ic
                               JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
                               WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id
                                 AND ((ic.key_ordinal=1 AND c.name='inicio_tareas_workflow_id_tarea')
                                   OR (ic.key_ordinal=2 AND c.name='id_usuario_workflow')
                                   OR (ic.key_ordinal=3 AND c.name='operacion')
                                   OR (ic.key_ordinal=4 AND c.name='client_request_id'))) = 4
                    )
                    THEN 1 ELSE 0 END AS bit) AS IdempotencySchemaContractSatisfied;
            """, new { WorkflowSchema = topology.WorkflowSchema, RadicacionSchema = topology.RadicacionSchema ?? topology.WorkflowSchema, Requires = topology.RequiresRadicacionUpdate, RequiresManualContext = topology.RequiresManualRadicacionContext }, cancellationToken: cancellationToken);
        return await connection.QuerySingleAsync<WorkflowTopologyMetadata>(command).ConfigureAwait(false);
    }
}
