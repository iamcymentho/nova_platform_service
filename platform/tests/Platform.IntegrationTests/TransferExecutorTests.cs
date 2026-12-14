using Platform.Application.Ports;
using Platform.Domain.Transfers;
using Platform.Shared.Errors;
using Platform.Shared.Idempotency;
using Platform.Shared.Money;

namespace Platform.IntegrationTests;

[Collection(PostgresCollection.Name)]
public class TransferExecutorTests(PostgresFixture db)
{
    private static TransferExecutionRequest Request(Guid src, Guid dst, long amountKobo, string idempotencyKey, string payload = "{}") =>
        new(src, dst, Kobo.FromKobo(amountKobo), idempotencyKey, PayloadHasher.ComputeHashHex(payload), "ref", Guid.NewGuid().ToString(), "test");

    [Fact]
    public async Task Posted_transfer_has_matching_debit_and_credit_journal_entries_summing_to_zero()
    {
        var source = await db.CreateWalletAsync(initialBalanceKobo: 100_000);
        var destination = await db.CreateWalletAsync();
        var key = Guid.NewGuid().ToString();

        var outcome = await db.TransferExecutor.ExecuteAsync(Request(source, destination, 50_000, key), CancellationToken.None);

        Assert.Equal(TransferStatus.Posted, outcome.Status);

        var sum = await db.ExecuteScalarAsync<long>(
            $"select coalesce(sum(case when direction = 'DR' then amount_kobo else -amount_kobo end), 0) from ledger.journal_entries where transfer_id = '{outcome.TransferId}'");
        Assert.Equal(0, sum);

        var entryCount = await db.ExecuteScalarAsync<long>(
            $"select count(*) from ledger.journal_entries where transfer_id = '{outcome.TransferId}'");
        Assert.Equal(2, entryCount);
    }

    [Fact]
    public async Task Posted_transfer_moves_the_correct_amount_between_balances()
    {
        var source = await db.CreateWalletAsync(initialBalanceKobo: 100_000);
        var destination = await db.CreateWalletAsync(initialBalanceKobo: 10_000);

        await db.TransferExecutor.ExecuteAsync(Request(source, destination, 30_000, Guid.NewGuid().ToString()), CancellationToken.None);

        var sourceBalance = await db.ExecuteScalarAsync<long>($"select balance_kobo from ledger.wallets where id = '{source}'");
        var destinationBalance = await db.ExecuteScalarAsync<long>($"select balance_kobo from ledger.wallets where id = '{destination}'");
        Assert.Equal(70_000, sourceBalance);
        Assert.Equal(40_000, destinationBalance);
    }

    [Fact]
    public async Task Replaying_the_same_idempotency_key_and_payload_returns_the_same_outcome_without_moving_money_again()
    {
        var source = await db.CreateWalletAsync(initialBalanceKobo: 100_000);
        var destination = await db.CreateWalletAsync();
        var key = Guid.NewGuid().ToString();

        var first = await db.TransferExecutor.ExecuteAsync(Request(source, destination, 10_000, key), CancellationToken.None);
        var replay = await db.TransferExecutor.ExecuteAsync(Request(source, destination, 10_000, key), CancellationToken.None);

        Assert.Equal(first.TransferId, replay.TransferId);
        Assert.True(replay.IsIdempotentReplay);

        var sourceBalance = await db.ExecuteScalarAsync<long>($"select balance_kobo from ledger.wallets where id = '{source}'");
        Assert.Equal(90_000, sourceBalance);

        var transferCount = await db.ExecuteScalarAsync<long>($"select count(*) from ledger.transfers where idempotency_key = '{key}'");
        Assert.Equal(1, transferCount);
    }

    [Fact]
    public async Task Same_idempotency_key_with_a_different_payload_is_rejected()
    {
        var source = await db.CreateWalletAsync(initialBalanceKobo: 100_000);
        var destination = await db.CreateWalletAsync();
        var key = Guid.NewGuid().ToString();

        await db.TransferExecutor.ExecuteAsync(Request(source, destination, 10_000, key, payload: "{\"a\":1}"), CancellationToken.None);

        var ex = await Assert.ThrowsAsync<IdempotencyKeyReusedException>(() =>
            db.TransferExecutor.ExecuteAsync(Request(source, destination, 10_000, key, payload: "{\"a\":2}"), CancellationToken.None));

        Assert.Equal(422, ex.StatusCode);
    }

    [Fact]
    public async Task Insufficient_funds_is_rejected_and_the_rejection_is_stored_for_idempotency_replay()
    {
        var source = await db.CreateWalletAsync(initialBalanceKobo: 1_000);
        var destination = await db.CreateWalletAsync();
        var key = Guid.NewGuid().ToString();

        await Assert.ThrowsAsync<InsufficientFundsException>(() =>
            db.TransferExecutor.ExecuteAsync(Request(source, destination, 10_000, key), CancellationToken.None));

        // Replaying the exact same request must return the stored rejection, not re-run the rules.
        var replayed = await Assert.ThrowsAsync<ReplayedRejectionException>(() =>
            db.TransferExecutor.ExecuteAsync(Request(source, destination, 10_000, key), CancellationToken.None));

        Assert.Equal(ProblemTypes.InsufficientFunds, replayed.ProblemType);
        Assert.Equal(422, replayed.StatusCode);

        var sourceBalance = await db.ExecuteScalarAsync<long>($"select balance_kobo from ledger.wallets where id = '{source}'");
        Assert.Equal(1_000, sourceBalance);
    }

    [Fact]
    public async Task Transfer_to_a_nonexistent_wallet_is_not_found()
    {
        var source = await db.CreateWalletAsync(initialBalanceKobo: 100_000);

        var ex = await Assert.ThrowsAsync<NotFoundDomainException>(() =>
            db.TransferExecutor.ExecuteAsync(Request(source, Guid.NewGuid(), 1_000, Guid.NewGuid().ToString()), CancellationToken.None));

        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task Statement_reads_the_journal_entries_for_a_wallet()
    {
        var source = await db.CreateWalletAsync(initialBalanceKobo: 100_000);
        var destination = await db.CreateWalletAsync();

        var outcome = await db.TransferExecutor.ExecuteAsync(Request(source, destination, 25_000, Guid.NewGuid().ToString()), CancellationToken.None);

        var page = await db.StatementRepository.GetPageAsync(source, cursor: null, pageSize: 10, CancellationToken.None);

        Assert.Contains(page.Entries, e => e.TransferId == outcome.TransferId && e.Direction == JournalDirection.Debit && e.AmountKobo == 25_000);
    }
}
