using NovaWallet.Infrastructure.Contracts;

namespace NovaWallet.Infrastructure;

/// <summary>Typed client for the platform's ledger HTTP surface (section 2.2). NovaWallet never touches the ledger database directly.</summary>
public interface IPlatformLedgerClient
{
    Task<CreateWalletResponse> CreateWalletAsync(CreateWalletRequest request, CancellationToken ct);

    Task<WalletBalanceResponse> GetBalanceAsync(Guid walletId, CancellationToken ct);

    Task<(TransferResponse Response, bool IsReplay)> CreditAsync(Guid walletId, CreditWalletRequest request, string idempotencyKey, CancellationToken ct);

    Task<(TransferResponse Response, bool IsReplay)> TransferAsync(TransferRequest request, string idempotencyKey, CancellationToken ct);

    Task<StatementResponse> GetStatementAsync(Guid walletId, string? cursor, int pageSize, CancellationToken ct);
}
