using Platform.Application.Ports;
using Platform.Domain.Transfers;
using Platform.Domain.Wallets;

namespace Platform.Api.Services;

public interface IWalletsService
{
    Task<Guid> CreateWalletAsync(Guid customerId, CancellationToken ct);

    Task<(WalletSnapshot Wallet, DateTimeOffset AsOf)> GetBalanceAsync(Guid walletId, Guid callerCustomerId, CancellationToken ct);

    Task<TransferOutcome> CreditAsync(
        Guid walletId, Guid callerCustomerId, string rawBody, string amountNaira, string? reference,
        string idempotencyKey, string correlationId, CancellationToken ct);

    Task<StatementPage> GetStatementAsync(Guid walletId, Guid callerCustomerId, string? cursor, int pageSize, CancellationToken ct);
}
