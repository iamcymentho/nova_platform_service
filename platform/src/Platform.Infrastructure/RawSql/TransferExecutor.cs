using System.Data;
using Npgsql;
using Platform.Domain.Transfers;
using Platform.Domain.Wallets;
using Platform.Application.Ports;
using Platform.Domain.Rules;
using Platform.Domain.Limits;
using Platform.Domain.Outbox;
using Platform.Shared.Errors;
using Platform.Shared.Money;
using Platform.Shared.Time;

namespace Platform.Infrastructure.RawSql;

/// <summary>
/// Implements the locked transfer transaction exactly as section 6.3 describes it: one DB transaction,
/// explicit row locks in ascending wallet id order, no network calls while the locks are held. This is
/// deliberately raw ADO.NET (not EF Core) per section 3's data-access choice for the money path.
/// </summary>
public sealed class TransferExecutor(NpgsqlDataSource dataSource, IClock clock) : ITransferExecutor
{
    private const string PostgresUniqueViolation = "23505";
    private const string PostgresForeignKeyViolation = "23503";
    private const string PostgresSerializationFailure = "40001";
    private const string PostgresDeadlockDetected = "40P01";

    public async Task<TransferOutcome> ExecuteAsync(TransferExecutionRequest request, CancellationToken ct)
    {
        const int maxTransientRetries = 3;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await ExecuteOnceAsync(request, ct);
            }
            catch (PostgresException ex) when (
                (ex.SqlState == PostgresSerializationFailure || ex.SqlState == PostgresDeadlockDetected)
                && attempt < maxTransientRetries)
            {
                await Task.Delay(Random.Shared.Next(50, 150), ct);
            }
            catch (PostgresException ex) when (
                ex.SqlState == PostgresSerializationFailure || ex.SqlState == PostgresDeadlockDetected)
            {
                throw new ConcurrencyConflictException();
            }
        }
    }

    private async Task<TransferOutcome> ExecuteOnceAsync(TransferExecutionRequest request, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        var transferId = Guid.NewGuid();
        var now = clock.UtcNow;

        // Step 1: claim the idempotency key by inserting PENDING. A unique violation means someone else holds it.
        try
        {
            await using var insertCmd = connection.CreateCommand();
            insertCmd.Transaction = transaction;
            insertCmd.CommandText = """
                insert into ledger.transfers
                    (id, source_wallet_id, destination_wallet_id, amount_kobo, status, idempotency_key, payload_hash, reference, created_at)
                values
                    (@id, @src, @dst, @amount, 'PENDING', @key, @hash, @reference, @now)
                """;
            insertCmd.Parameters.AddWithValue("id", transferId);
            insertCmd.Parameters.AddWithValue("src", request.SourceWalletId);
            insertCmd.Parameters.AddWithValue("dst", request.DestinationWalletId);
            insertCmd.Parameters.AddWithValue("amount", request.Amount.Value);
            insertCmd.Parameters.AddWithValue("key", request.IdempotencyKey);
            insertCmd.Parameters.AddWithValue("hash", Convert.FromHexString(request.PayloadHashHex));
            insertCmd.Parameters.AddWithValue("reference", (object?)request.Reference ?? DBNull.Value);
            insertCmd.Parameters.AddWithValue("now", now);
            await insertCmd.ExecuteNonQueryAsync(ct);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresUniqueViolation)
        {
            await transaction.RollbackAsync(ct);
            return await HandleExistingKeyAsync(connection, request, ct);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresForeignKeyViolation)
        {
            // Source or destination wallet id does not exist. Nothing was persisted, so the idempotency
            // key is not claimed and a retry with corrected ids is treated as a fresh request.
            await transaction.RollbackAsync(ct);
            throw new NotFoundDomainException("Source or destination wallet was not found.");
        }

        // Step 2: lock both wallets, ascending id order.
        var ids = new[] { request.SourceWalletId, request.DestinationWalletId };
        Array.Sort(ids);

        var wallets = new Dictionary<Guid, WalletSnapshot>();
        await using (var lockCmd = connection.CreateCommand())
        {
            lockCmd.Transaction = transaction;
            lockCmd.CommandText = """
                select id, customer_id, currency, balance_kobo, status, version
                from ledger.wallets
                where id = any(@ids)
                order by id
                for update
                """;
            lockCmd.Parameters.AddWithValue("ids", ids);
            await using var reader = await lockCmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var id = reader.GetGuid(0);
                wallets[id] = new WalletSnapshot(
                    id,
                    reader.GetGuid(1),
                    reader.GetString(2),
                    Kobo.FromKobo(reader.GetInt64(3)),
                    Enum.Parse<WalletStatus>(ToPascalCase(reader.GetString(4))),
                    reader.GetInt64(5));
            }
        }

        wallets.TryGetValue(request.SourceWalletId, out var source);
        wallets.TryGetValue(request.DestinationWalletId, out var destination);

        try
        {
            // Step 3: validate.
            TransferRules.ValidateWalletExists(source, "Source");
            TransferRules.ValidateWalletExists(destination, "Destination");
            TransferRules.ValidateWalletActive(source!, "Source");
            TransferRules.ValidateWalletActive(destination!, "Destination");
            TransferRules.ValidateAmountPositive(request.Amount);
            TransferRules.ValidateDistinctWallets(request.SourceWalletId, request.DestinationWalletId);
            TransferRules.ValidateSufficientFunds(source!, request.Amount);

            // Step 4: daily limit, queried while the source lock is held.
            var midnightWatUtc = WestAfricaTime.MidnightTodayUtc(now);
            long alreadySpent;
            await using (var limitCmd = connection.CreateCommand())
            {
                limitCmd.Transaction = transaction;
                limitCmd.CommandText = """
                    select coalesce(sum(amount_kobo), 0)
                    from ledger.transfers
                    where source_wallet_id = @src and status = 'POSTED' and created_at >= @midnight
                    """;
                limitCmd.Parameters.AddWithValue("src", request.SourceWalletId);
                limitCmd.Parameters.AddWithValue("midnight", midnightWatUtc);
                alreadySpent = Convert.ToInt64((await limitCmd.ExecuteScalarAsync(ct))!);
            }
            TransferRules.ValidateDailyLimit(Kobo.FromKobo(alreadySpent), request.Amount, DailyLimitPolicy.DefaultDailyLimit);
        }
        catch (DomainException rejection)
        {
            // The PENDING row inserted in step 1 is still open in this same transaction - update it to
            // REJECTED and commit, instead of rolling back, so the row (and its idempotency key) survive
            // for a replay to find (section 6.2: a replayed rejection returns the stored outcome, not a
            // freshly re-run validation).
            await using (var rejectCmd = connection.CreateCommand())
            {
                rejectCmd.Transaction = transaction;
                rejectCmd.CommandText = "update ledger.transfers set status = 'REJECTED', rejection_problem_type = @problemType where id = @id";
                rejectCmd.Parameters.AddWithValue("id", transferId);
                rejectCmd.Parameters.AddWithValue("problemType", rejection.ProblemType);
                await rejectCmd.ExecuteNonQueryAsync(ct);
            }
            await transaction.CommitAsync(ct);
            throw;
        }

        // Steps 5-9: journal entries, balance updates, audit rows, outbox row, status update - all in this transaction.
        await using (var journalCmd = connection.CreateCommand())
        {
            journalCmd.Transaction = transaction;
            journalCmd.CommandText = """
                insert into ledger.journal_entries (transfer_id, wallet_id, direction, amount_kobo, created_at)
                values (@transferId, @src, 'DR', @amount, @now), (@transferId, @dst, 'CR', @amount, @now)
                """;
            journalCmd.Parameters.AddWithValue("transferId", transferId);
            journalCmd.Parameters.AddWithValue("src", request.SourceWalletId);
            journalCmd.Parameters.AddWithValue("dst", request.DestinationWalletId);
            journalCmd.Parameters.AddWithValue("amount", request.Amount.Value);
            journalCmd.Parameters.AddWithValue("now", now);
            await journalCmd.ExecuteNonQueryAsync(ct);
        }

        var sourceAfter = source!.BalanceKobo.Value - request.Amount.Value;
        var destinationAfter = destination!.BalanceKobo.Value + request.Amount.Value;

        await using (var balanceCmd = connection.CreateCommand())
        {
            balanceCmd.Transaction = transaction;
            balanceCmd.CommandText = """
                update ledger.wallets set balance_kobo = balance_kobo - @amount, version = version + 1 where id = @src;
                update ledger.wallets set balance_kobo = balance_kobo + @amount, version = version + 1 where id = @dst;
                """;
            balanceCmd.Parameters.AddWithValue("src", request.SourceWalletId);
            balanceCmd.Parameters.AddWithValue("dst", request.DestinationWalletId);
            balanceCmd.Parameters.AddWithValue("amount", request.Amount.Value);
            await balanceCmd.ExecuteNonQueryAsync(ct);
        }

        await using (var auditCmd = connection.CreateCommand())
        {
            auditCmd.Transaction = transaction;
            auditCmd.CommandText = """
                insert into ledger.audit_log (entity_type, entity_id, before_kobo, after_kobo, actor, correlation_id, created_at)
                values
                    ('wallet', @src, @srcBefore, @srcAfter, @actor, @correlationId, @now),
                    ('wallet', @dst, @dstBefore, @dstAfter, @actor, @correlationId, @now)
                """;
            auditCmd.Parameters.AddWithValue("src", request.SourceWalletId);
            auditCmd.Parameters.AddWithValue("dst", request.DestinationWalletId);
            auditCmd.Parameters.AddWithValue("srcBefore", source.BalanceKobo.Value);
            auditCmd.Parameters.AddWithValue("srcAfter", sourceAfter);
            auditCmd.Parameters.AddWithValue("dstBefore", destination.BalanceKobo.Value);
            auditCmd.Parameters.AddWithValue("dstAfter", destinationAfter);
            auditCmd.Parameters.AddWithValue("actor", request.Actor);
            auditCmd.Parameters.AddWithValue("correlationId", request.CorrelationId);
            auditCmd.Parameters.AddWithValue("now", now);
            await auditCmd.ExecuteNonQueryAsync(ct);
        }

        var eventPayload = System.Text.Json.JsonSerializer.Serialize(new TransferPostedEventV1(
            1, transferId, request.SourceWalletId, request.DestinationWalletId, request.Amount.Value, now));

        await using (var outboxCmd = connection.CreateCommand())
        {
            outboxCmd.Transaction = transaction;
            outboxCmd.CommandText = """
                insert into ledger.outbox_messages (topic, message_key, payload_json, schema_version, created_at)
                values (@topic, @key, @payload::jsonb, 1, @now)
                """;
            outboxCmd.Parameters.AddWithValue("topic", OutboxTopics.WalletTransferPostedV1);
            outboxCmd.Parameters.AddWithValue("key", transferId.ToString());
            outboxCmd.Parameters.AddWithValue("payload", eventPayload);
            outboxCmd.Parameters.AddWithValue("now", now);
            await outboxCmd.ExecuteNonQueryAsync(ct);
        }

        await using (var statusCmd = connection.CreateCommand())
        {
            statusCmd.Transaction = transaction;
            statusCmd.CommandText = "update ledger.transfers set status = 'POSTED' where id = @id";
            statusCmd.Parameters.AddWithValue("id", transferId);
            await statusCmd.ExecuteNonQueryAsync(ct);
        }

        await transaction.CommitAsync(ct);

        return new TransferOutcome(
            transferId, TransferStatus.Posted, now, request.SourceWalletId, request.DestinationWalletId,
            request.Amount.Value, request.Reference, IsIdempotentReplay: false);
    }

    /// <summary>Section 6.2's table, applied once we know a transfer already exists for this idempotency key.</summary>
    private static async Task<TransferOutcome> HandleExistingKeyAsync(NpgsqlConnection connection, TransferExecutionRequest request, CancellationToken ct)
    {
        await using var selectCmd = connection.CreateCommand();
        selectCmd.CommandText = """
            select id, source_wallet_id, destination_wallet_id, amount_kobo, status, payload_hash, reference, created_at, rejection_problem_type
            from ledger.transfers
            where idempotency_key = @key
            """;
        selectCmd.Parameters.AddWithValue("key", request.IdempotencyKey);
        await using var reader = await selectCmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            throw new ConcurrencyConflictException("Idempotency key claim disappeared unexpectedly.");

        var existingHash = Convert.ToHexString((byte[])reader["payload_hash"]);
        if (!string.Equals(existingHash, request.PayloadHashHex, StringComparison.OrdinalIgnoreCase))
            throw new IdempotencyKeyReusedException();

        var status = reader.GetString(4);
        return status switch
        {
            "PENDING" => throw new IdempotencyRequestInProgressException(),
            "POSTED" => new TransferOutcome(
                reader.GetGuid(0), TransferStatus.Posted, reader.GetFieldValue<DateTimeOffset>(7),
                reader.GetGuid(1), reader.GetGuid(2), reader.GetInt64(3),
                reader.IsDBNull(6) ? null : reader.GetString(6), IsIdempotentReplay: true),
            "REJECTED" => throw ReplayStoredRejection(reader),
            _ => throw new ConcurrencyConflictException($"Unexpected transfer status '{status}' for idempotency key replay.")
        };
    }

    private static ReplayedRejectionException ReplayStoredRejection(NpgsqlDataReader reader)
    {
        var problemType = reader.IsDBNull(8) ? Shared.Errors.ProblemTypes.InternalError : reader.GetString(8);
        return new ReplayedRejectionException(problemType, Shared.Errors.ProblemTypes.StatusCodeFor(problemType),
            "The transfer with this idempotency key was previously rejected.");
    }

    private static string ToPascalCase(string upperStatus) => upperStatus switch
    {
        "ACTIVE" => nameof(WalletStatus.Active),
        "FROZEN" => nameof(WalletStatus.Frozen),
        "CLOSED" => nameof(WalletStatus.Closed),
        _ => throw new InvalidOperationException($"Unknown wallet status '{upperStatus}'.")
    };
}
