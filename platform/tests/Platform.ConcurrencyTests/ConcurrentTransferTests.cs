using Platform.Application.Ports;
using Platform.Domain.Transfers;
using Platform.IntegrationTests;
using Platform.Shared.Errors;
using Platform.Shared.Idempotency;
using Platform.Shared.Money;

namespace Platform.ConcurrencyTests;

/// <summary>xUnit collection fixtures are wired per test assembly, so this assembly needs its own
/// definition even though it reuses Platform.IntegrationTests' PostgresFixture.</summary>
[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}

/// <summary>
/// Section 16's concurrency and idempotency rows: these must fail if `SELECT ... FOR UPDATE` is removed
/// from TransferExecutor (verified once by hand - see docs/STATUS.md - and recorded in the README per the
/// brief's instruction to prove the test is not vacuous).
/// </summary>
[Collection(PostgresCollection.Name)]
public class ConcurrentTransferTests(PostgresFixture db)
{
    private static TransferExecutionRequest Request(Guid src, Guid dst, long amountKobo, string idempotencyKey, string payload) =>
        new(src, dst, Kobo.FromKobo(amountKobo), idempotencyKey, PayloadHasher.ComputeHashHex(payload), "ref", Guid.NewGuid().ToString(), "test");

    [Fact]
    public async Task Fifty_parallel_transfers_from_one_wallet_never_drive_the_balance_negative()
    {
        const int attempts = 50;
        const long amountPerTransfer = 10_000; // only 20 of these can succeed against a 200_000 balance
        const long startingBalance = 200_000;

        var source = await db.CreateWalletAsync(initialBalanceKobo: startingBalance);
        var destinations = new Guid[attempts];
        for (var i = 0; i < attempts; i++)
            destinations[i] = await db.CreateWalletAsync();

        var tasks = Enumerable.Range(0, attempts).Select(async i =>
        {
            try
            {
                await db.TransferExecutor.ExecuteAsync(
                    Request(source, destinations[i], amountPerTransfer, Guid.NewGuid().ToString(), payload: $"{{\"i\":{i}}}"),
                    CancellationToken.None);
                return true;
            }
            catch (InsufficientFundsException)
            {
                return false;
            }
            catch (ConcurrencyConflictException)
            {
                // 50 inserts all referencing the same source wallet contend for its FK-induced row lock at
                // insert time, then race to upgrade to FOR UPDATE - Postgres can genuinely deadlock that
                // upgrade under this much contention on one row. TransferExecutor retries and then
                // surfaces 409 Conflict, which a real caller is expected to retry (section 7.2); it is not
                // a failure of the invariant this test is proving (final balance never negative).
                return false;
            }
        });
        var results = await Task.WhenAll(tasks);

        var succeeded = results.Count(r => r);
        var sourceBalance = await db.ExecuteScalarAsync<long>($"select balance_kobo from ledger.wallets where id = '{source}'");

        Assert.True(sourceBalance >= 0, $"Source balance went negative: {sourceBalance}");
        Assert.Equal(startingBalance - succeeded * amountPerTransfer, sourceBalance);

        // Total money in the system is conserved: nothing was created or destroyed.
        var totalDestinationBalance = await db.ExecuteScalarAsync<long>(
            $"select coalesce(sum(balance_kobo), 0) from ledger.wallets where id = any(array[{string.Join(",", destinations.Select(d => $"'{d}'"))}]::uuid[])");
        Assert.Equal(startingBalance - sourceBalance, totalDestinationBalance);
    }

    [Fact]
    public async Task Fifty_parallel_requests_with_the_same_idempotency_key_produce_exactly_one_transfer_and_identical_responses()
    {
        const int attempts = 50;
        var source = await db.CreateWalletAsync(initialBalanceKobo: 1_000_000);
        var destination = await db.CreateWalletAsync();
        var key = Guid.NewGuid().ToString();

        var tasks = Enumerable.Range(0, attempts).Select(_ =>
            db.TransferExecutor.ExecuteAsync(Request(source, destination, 5_000, key, payload: "{\"fixed\":true}"), CancellationToken.None));

        // Some callers may observe IdempotencyRequestInProgressException (409) if they race the very first
        // insert before it commits - that is the documented, correct behaviour (section 6.2), not a bug, so
        // we retry those specific callers once; everyone must eventually agree on the same transfer.
        var outcomes = new TransferOutcome[attempts];
        await Task.WhenAll(Enumerable.Range(0, attempts).Select(async i =>
        {
            for (var retry = 0; ; retry++)
            {
                try
                {
                    outcomes[i] = await db.TransferExecutor.ExecuteAsync(
                        Request(source, destination, 5_000, key, payload: "{\"fixed\":true}"), CancellationToken.None);
                    return;
                }
                catch (IdempotencyRequestInProgressException) when (retry < 20)
                {
                    await Task.Delay(25);
                }
            }
        }));

        var distinctTransferIds = outcomes.Select(o => o.TransferId).Distinct().ToArray();
        Assert.Single(distinctTransferIds);
        Assert.All(outcomes, o => Assert.Equal(outcomes[0].AmountKobo, o.AmountKobo));

        var transferCount = await db.ExecuteScalarAsync<long>($"select count(*) from ledger.transfers where idempotency_key = '{key}'");
        Assert.Equal(1, transferCount);

        var sourceBalance = await db.ExecuteScalarAsync<long>($"select balance_kobo from ledger.wallets where id = '{source}'");
        Assert.Equal(995_000, sourceBalance); // moved exactly once, not fifty times
    }
}
