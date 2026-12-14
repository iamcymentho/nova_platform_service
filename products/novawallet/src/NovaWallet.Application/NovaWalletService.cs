using Microsoft.Extensions.Logging;
using NovaWallet.Infrastructure;
using NovaWallet.Infrastructure.Contracts;

namespace NovaWallet.Application;

/// <summary>
/// For Phase 0 this is a thin pass-through to the platform's ledger. NovaWallet does not own balances
/// (section 2.2) - there is no local business rule here yet beyond forwarding the call and mapping errors
/// that bubble up as PlatformApiException into whatever NovaWallet's own exception handler expects.
/// </summary>
public sealed class NovaWalletService(IPlatformLedgerClient platform, ILogger<NovaWalletService> logger) : INovaWalletService
{
    public Task<CreateWalletResponse> CreateWalletAsync(Guid customerId, CancellationToken ct) =>
        Guarded(() => platform.CreateWalletAsync(new CreateWalletRequest(customerId), ct), "create wallet for customer {CustomerId}", customerId);

    public Task<WalletBalanceResponse> GetBalanceAsync(Guid walletId, CancellationToken ct) =>
        Guarded(() => platform.GetBalanceAsync(walletId, ct), "read balance for wallet {WalletId}", walletId);

    public Task<(TransferResponse, bool)> CreditAsync(Guid walletId, string amountNaira, string? reference, string idempotencyKey, CancellationToken ct) =>
        Guarded(() => platform.CreditAsync(walletId, new CreditWalletRequest(amountNaira, reference), idempotencyKey, ct), "credit wallet {WalletId}", walletId);

    public Task<(TransferResponse, bool)> TransferAsync(Guid sourceWalletId, Guid destinationWalletId, string amountNaira, string? reference, string idempotencyKey, CancellationToken ct) =>
        Guarded(() => platform.TransferAsync(new TransferRequest(sourceWalletId, destinationWalletId, amountNaira, reference), idempotencyKey, ct),
            "transfer from {WalletId}", sourceWalletId);

    public Task<StatementResponse> GetStatementAsync(Guid walletId, string? cursor, int pageSize, CancellationToken ct) =>
        Guarded(() => platform.GetStatementAsync(walletId, cursor, pageSize, ct), "read statement for wallet {WalletId}", walletId);

    private async Task<T> Guarded<T>(Func<Task<T>> action, string message, object arg)
    {
        try
        {
            return await action();
        }
        catch (Exception ex) when (ex is not PlatformApiException)
        {
            logger.LogError(ex, "Unexpected failure calling the platform to " + message, arg);
            throw;
        }
    }
}
