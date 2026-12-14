using NovaWallet.Infrastructure.Contracts;

namespace NovaWallet.Application;

/// <summary>Product-level orchestration (section 2.2). Owns NovaWallet's own validation; the platform owns the ledger.</summary>
public interface INovaWalletService
{
    Task<CreateWalletResponse> CreateWalletAsync(Guid customerId, CancellationToken ct);

    Task<WalletBalanceResponse> GetBalanceAsync(Guid walletId, CancellationToken ct);

    Task<(TransferResponse Response, bool IsReplay)> CreditAsync(Guid walletId, string amountNaira, string? reference, string idempotencyKey, CancellationToken ct);

    Task<(TransferResponse Response, bool IsReplay)> TransferAsync(Guid sourceWalletId, Guid destinationWalletId, string amountNaira, string? reference, string idempotencyKey, CancellationToken ct);

    Task<StatementResponse> GetStatementAsync(Guid walletId, string? cursor, int pageSize, CancellationToken ct);
}
