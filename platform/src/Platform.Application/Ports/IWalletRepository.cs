using Platform.Domain.Wallets;

namespace Platform.Application.Ports;

/// <summary>
/// Simple, non-locking reads and the wallet-create write. Implemented in Platform.Persistence with EF Core.
/// The money-moving path does NOT go through this interface - see ITransferExecutor.
/// </summary>
public interface IWalletRepository
{
    Task<WalletSnapshot?> GetByIdAsync(Guid walletId, CancellationToken ct);

    Task<Guid> CreateAsync(Guid customerId, CancellationToken ct);
}
