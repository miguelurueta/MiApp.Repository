using Dapper;
using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.Repositorio.DataAccess;
using Microsoft.Extensions.Configuration;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public interface IWorkflowEventCatalogRepository
{
    Task<IReadOnlyList<WorkflowEventCatalogEntry>> GetConfiguredEventsAsync(
        WorkflowEventContext context,
        WorkflowEventPhase phase,
        CancellationToken cancellationToken);
}

public interface IWorkflowOutboxRepository
{
    Task PersistAsync(
        IReadOnlyList<WorkflowOutboxIntent> intents,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);

    Task<WorkflowOutboxClaim?> ClaimNextAsync(
        string leaseOwner,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken);

    Task MarkSucceededAsync(
        WorkflowOutboxClaim claim,
        WorkflowEventDispatchResult result,
        CancellationToken cancellationToken);

    Task MarkRetryAsync(
        WorkflowOutboxClaim claim,
        WorkflowEventDispatchResult result,
        DateTimeOffset nextAttemptAtUtc,
        CancellationToken cancellationToken);

    Task MarkDeadLetterAsync(
        WorkflowOutboxClaim claim,
        WorkflowEventDispatchResult result,
        CancellationToken cancellationToken);
}

/// <summary>
/// Safe default until an approved database-backed event catalog is configured.
/// It preserves the existing transition behavior and prevents legacy scripts,
/// plugins or client-selected handlers from becoming executable implicitly.
/// </summary>
public sealed class DisabledWorkflowEventCatalogRepository : IWorkflowEventCatalogRepository
{
    public Task<IReadOnlyList<WorkflowEventCatalogEntry>> GetConfiguredEventsAsync(
        WorkflowEventContext context,
        WorkflowEventPhase phase,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<WorkflowEventCatalogEntry>>([]);
    }
}

/// <summary>
/// Safe default for deployments where no posterior workflow events are
/// configured. Unexpected non-empty writes fail fast so missing persistence
/// cannot silently discard approved integration work.
/// </summary>
public sealed class DisabledWorkflowOutboxRepository : IWorkflowOutboxRepository
{
    public Task PersistAsync(
        IReadOnlyList<WorkflowOutboxIntent> intents,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(intents);
        ArgumentNullException.ThrowIfNull(scope);
        cancellationToken.ThrowIfCancellationRequested();

        if (intents.Count > 0)
        {
            throw new InvalidOperationException(
                "Workflow event outbox persistence is not configured for approved posterior events.");
        }

        return Task.CompletedTask;
    }

    public Task<WorkflowOutboxClaim?> ClaimNextAsync(
        string leaseOwner,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<WorkflowOutboxClaim?>(null);
    }

    public Task MarkSucceededAsync(
        WorkflowOutboxClaim claim,
        WorkflowEventDispatchResult result,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(result);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public Task MarkRetryAsync(
        WorkflowOutboxClaim claim,
        WorkflowEventDispatchResult result,
        DateTimeOffset nextAttemptAtUtc,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(result);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public Task MarkDeadLetterAsync(
        WorkflowOutboxClaim claim,
        WorkflowEventDispatchResult result,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(result);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}

/// <summary>
/// Database-backed outbox repository for approved posterior workflow events.
/// Inserts are idempotent by event/version/transition/idempotency key and
/// worker claims use a persisted lease with compare-and-swap updates.
/// </summary>
public sealed class DapperWorkflowOutboxRepository : IWorkflowOutboxRepository
{
    private const string DefaultAlias = "WF";
    private readonly IDbConnectionFactory _connectionFactory;
    private readonly IWorkflowDatabaseDialect _dialect;
    private readonly string _workerAlias;

    public DapperWorkflowOutboxRepository(
        IDbConnectionFactory connectionFactory,
        IWorkflowDatabaseDialect dialect,
        IConfiguration configuration)
    {
        _connectionFactory = connectionFactory;
        _dialect = dialect;
        _workerAlias = configuration["Workflow:Terminar:Outbox:Alias"]?.Trim() ?? DefaultAlias;
        if (string.IsNullOrWhiteSpace(_workerAlias))
        {
            _workerAlias = DefaultAlias;
        }
    }

    public async Task PersistAsync(
        IReadOnlyList<WorkflowOutboxIntent> intents,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(intents);
        ArgumentNullException.ThrowIfNull(scope);
        cancellationToken.ThrowIfCancellationRequested();

        if (intents.Count == 0)
        {
            return;
        }

        foreach (var intent in intents)
        {
            var sql = _dialect.EngineName.Equals("sqlserver", StringComparison.OrdinalIgnoreCase)
                ? SqlServerInsertSql
                : MySqlInsertSql;
            var affected = await scope.Connection.ExecuteAsync(new CommandDefinition(
                string.Format(System.Globalization.CultureInfo.InvariantCulture, sql, TableName),
                CreateInsertParameters(intent),
                scope.Transaction,
                cancellationToken: cancellationToken)).ConfigureAwait(false);

            if (affected is not (0 or 1))
            {
                throw new InvalidOperationException("Workflow outbox idempotent insert affected an unexpected number of rows.");
            }
        }
    }

    public async Task<WorkflowOutboxClaim?> ClaimNextAsync(
        string leaseOwner,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();

        using var connection = await _connectionFactory.GetOpenConnectionAsync(_workerAlias).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;
        var candidate = await connection.QuerySingleOrDefaultAsync<OutboxRow>(new CommandDefinition(
            string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                _dialect.EngineName.Equals("sqlserver", StringComparison.OrdinalIgnoreCase) ? SqlServerClaimSelectSql : MySqlClaimSelectSql,
                TableName),
            new
            {
                PendingState = (int)WorkflowOutboxState.Pending,
                RetryState = (int)WorkflowOutboxState.RetryScheduled,
                Now = now
            },
            cancellationToken: cancellationToken)).ConfigureAwait(false);

        if (candidate is null)
        {
            return null;
        }

        var leaseExpiresAtUtc = now.Add(leaseDuration);
        var claimed = await connection.ExecuteAsync(new CommandDefinition(
            string.Format(System.Globalization.CultureInfo.InvariantCulture, ClaimUpdateSql, TableName),
            new
            {
                candidate.OutboxId,
                PendingState = (int)WorkflowOutboxState.Pending,
                RetryState = (int)WorkflowOutboxState.RetryScheduled,
                LeasedState = (int)WorkflowOutboxState.Leased,
                Now = now,
                LeaseOwner = leaseOwner,
                LeaseExpiresAtUtc = leaseExpiresAtUtc
            },
            cancellationToken: cancellationToken)).ConfigureAwait(false);

        return claimed == 1
            ? new WorkflowOutboxClaim(candidate.ToMessage(WorkflowOutboxState.Leased, leaseOwner, leaseExpiresAtUtc), leaseOwner, leaseExpiresAtUtc)
            : null;
    }

    public Task MarkSucceededAsync(
        WorkflowOutboxClaim claim,
        WorkflowEventDispatchResult result,
        CancellationToken cancellationToken) =>
        MarkTerminalAsync(claim, result, WorkflowOutboxState.Succeeded, null, cancellationToken);

    public Task MarkRetryAsync(
        WorkflowOutboxClaim claim,
        WorkflowEventDispatchResult result,
        DateTimeOffset nextAttemptAtUtc,
        CancellationToken cancellationToken) =>
        MarkTerminalAsync(claim, result, WorkflowOutboxState.RetryScheduled, nextAttemptAtUtc, cancellationToken);

    public Task MarkDeadLetterAsync(
        WorkflowOutboxClaim claim,
        WorkflowEventDispatchResult result,
        CancellationToken cancellationToken) =>
        MarkTerminalAsync(claim, result, WorkflowOutboxState.DeadLetter, null, cancellationToken);

    private async Task MarkTerminalAsync(
        WorkflowOutboxClaim claim,
        WorkflowEventDispatchResult result,
        WorkflowOutboxState state,
        DateTimeOffset? nextAttemptAtUtc,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(result);
        cancellationToken.ThrowIfCancellationRequested();

        using var connection = await _connectionFactory.GetOpenConnectionAsync(_workerAlias).ConfigureAwait(false);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            string.Format(System.Globalization.CultureInfo.InvariantCulture, MarkSql, TableName),
            new
            {
                claim.Message.OutboxId,
                ExpectedState = (int)WorkflowOutboxState.Leased,
                NewState = (int)state,
                claim.LeaseOwner,
                claim.LeaseExpiresAtUtc,
                NextAttemptAtUtc = nextAttemptAtUtc,
                SanitizedResult = result.SanitizedDetail,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            },
            cancellationToken: cancellationToken)).ConfigureAwait(false);

        if (affected != 1)
        {
            throw new InvalidOperationException("Workflow outbox lease compare-and-swap failed.");
        }
    }

    private string TableName => _dialect.WorkflowCrudTable("workflow_event_outbox");

    internal static object CreateInsertParameters(WorkflowOutboxIntent intent) => new
    {
        intent.OutboxId,
        intent.EventName,
        intent.Version,
        Phase = (int)intent.Phase,
        intent.HandlerKey,
        intent.PayloadJson,
        intent.IdempotencyKey,
        intent.CorrelationId,
        TransitionId = intent.Context.TransitionId,
        TaskId = intent.Context.TaskId,
        // Historical physical name retained for compatibility. It stores the
        // state created by either a Normal or Final transition.
        SuccessorTaskId = intent.Context.CreatedStateId,
        ConnectorId = intent.Context.ConnectorId,
        WorkflowUserId = intent.Context.WorkflowUserId,
        State = (int)WorkflowOutboxState.Pending,
        AttemptCount = 0,
        NextAttemptAtUtc = (DateTimeOffset?)null,
        LeaseExpiresAtUtc = (DateTimeOffset?)null,
        LeasedBy = (string?)null,
        SanitizedResult = (string?)null,
        CreatedAtUtc = intent.OccurredAtUtc,
        UpdatedAtUtc = intent.OccurredAtUtc
    };

    private const string MySqlInsertSql = """
        INSERT IGNORE INTO {0}
            (outbox_id, event_name, version, phase, handler_key, payload_json, idempotency_key, correlation_id,
             transition_id, task_id, successor_task_id, connector_id, workflow_user_id, state, attempt_count,
             next_attempt_utc, lease_expires_utc, leased_by, sanitized_result, created_at_utc, updated_at_utc)
        VALUES
            (@OutboxId, @EventName, @Version, @Phase, @HandlerKey, @PayloadJson, @IdempotencyKey, @CorrelationId,
             @TransitionId, @TaskId, @SuccessorTaskId, @ConnectorId, @WorkflowUserId, @State, @AttemptCount,
             @NextAttemptAtUtc, @LeaseExpiresAtUtc, @LeasedBy, @SanitizedResult, @CreatedAtUtc, @UpdatedAtUtc);
        """;

    private const string SqlServerInsertSql = """
        IF NOT EXISTS (
            SELECT 1
            FROM {0}
            WHERE event_name = @EventName
              AND version = @Version
              AND transition_id = @TransitionId
              AND idempotency_key = @IdempotencyKey
        )
        BEGIN
            INSERT INTO {0}
                (outbox_id, event_name, version, phase, handler_key, payload_json, idempotency_key, correlation_id,
                 transition_id, task_id, successor_task_id, connector_id, workflow_user_id, state, attempt_count,
                 next_attempt_utc, lease_expires_utc, leased_by, sanitized_result, created_at_utc, updated_at_utc)
            VALUES
                (@OutboxId, @EventName, @Version, @Phase, @HandlerKey, @PayloadJson, @IdempotencyKey, @CorrelationId,
                 @TransitionId, @TaskId, @SuccessorTaskId, @ConnectorId, @WorkflowUserId, @State, @AttemptCount,
                 @NextAttemptAtUtc, @LeaseExpiresAtUtc, @LeasedBy, @SanitizedResult, @CreatedAtUtc, @UpdatedAtUtc);
        END
        """;

    private const string MySqlClaimSelectSql = """
        SELECT
            outbox_id AS OutboxId,
            event_name AS EventName,
            version AS Version,
            phase AS Phase,
            handler_key AS HandlerKey,
            payload_json AS PayloadJson,
            idempotency_key AS IdempotencyKey,
            correlation_id AS CorrelationId,
            state AS State,
            attempt_count AS AttemptCount,
            next_attempt_utc AS NextAttemptAtUtc,
            lease_expires_utc AS LeaseExpiresAtUtc,
            leased_by AS LeasedBy,
            sanitized_result AS SanitizedResult,
            created_at_utc AS CreatedAtUtc,
            updated_at_utc AS UpdatedAtUtc
        FROM {0}
        WHERE state IN (@PendingState, @RetryState)
          AND (next_attempt_utc IS NULL OR next_attempt_utc <= @Now)
          AND (lease_expires_utc IS NULL OR lease_expires_utc <= @Now)
        ORDER BY created_at_utc ASC
        LIMIT 1;
        """;

    private const string SqlServerClaimSelectSql = """
        SELECT TOP (1)
            outbox_id AS OutboxId,
            event_name AS EventName,
            version AS Version,
            phase AS Phase,
            handler_key AS HandlerKey,
            payload_json AS PayloadJson,
            idempotency_key AS IdempotencyKey,
            correlation_id AS CorrelationId,
            state AS State,
            attempt_count AS AttemptCount,
            next_attempt_utc AS NextAttemptAtUtc,
            lease_expires_utc AS LeaseExpiresAtUtc,
            leased_by AS LeasedBy,
            sanitized_result AS SanitizedResult,
            created_at_utc AS CreatedAtUtc,
            updated_at_utc AS UpdatedAtUtc
        FROM {0}
        WHERE state IN (@PendingState, @RetryState)
          AND (next_attempt_utc IS NULL OR next_attempt_utc <= @Now)
          AND (lease_expires_utc IS NULL OR lease_expires_utc <= @Now)
        ORDER BY created_at_utc ASC;
        """;

    private const string ClaimUpdateSql = """
        UPDATE {0}
        SET state = @LeasedState,
            leased_by = @LeaseOwner,
            lease_expires_utc = @LeaseExpiresAtUtc,
            updated_at_utc = @Now
        WHERE outbox_id = @OutboxId
          AND state IN (@PendingState, @RetryState)
          AND (lease_expires_utc IS NULL OR lease_expires_utc <= @Now);
        """;

    private const string MarkSql = """
        UPDATE {0}
        SET state = @NewState,
            attempt_count = attempt_count + 1,
            next_attempt_utc = @NextAttemptAtUtc,
            sanitized_result = @SanitizedResult,
            lease_expires_utc = NULL,
            leased_by = NULL,
            updated_at_utc = @UpdatedAtUtc
        WHERE outbox_id = @OutboxId
          AND state = @ExpectedState
          AND leased_by = @LeaseOwner
          AND lease_expires_utc = @LeaseExpiresAtUtc;
        """;

    private sealed class OutboxRow
    {
        public Guid OutboxId { get; init; }
        public string EventName { get; init; } = string.Empty;
        public int Version { get; init; }
        public int Phase { get; init; }
        public string HandlerKey { get; init; } = string.Empty;
        public string PayloadJson { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
        public string CorrelationId { get; init; } = string.Empty;
        public int State { get; init; }
        public int AttemptCount { get; init; }
        public DateTimeOffset? NextAttemptAtUtc { get; init; }
        public DateTimeOffset? LeaseExpiresAtUtc { get; init; }
        public string? LeasedBy { get; init; }
        public string? SanitizedResult { get; init; }
        public DateTimeOffset CreatedAtUtc { get; init; }
        public DateTimeOffset UpdatedAtUtc { get; init; }

        public WorkflowOutboxMessage ToMessage(
            WorkflowOutboxState state,
            string leaseOwner,
            DateTimeOffset leaseExpiresAtUtc) =>
            new(
                OutboxId,
                EventName,
                Version,
                (WorkflowEventPhase)Phase,
                HandlerKey,
                PayloadJson,
                IdempotencyKey,
                CorrelationId,
                state,
                AttemptCount,
                NextAttemptAtUtc,
                leaseExpiresAtUtc,
                leaseOwner,
                SanitizedResult,
                CreatedAtUtc,
                UpdatedAtUtc);
    }
}
