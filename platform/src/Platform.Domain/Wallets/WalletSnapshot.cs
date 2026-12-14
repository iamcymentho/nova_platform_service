using Platform.Shared.Money;

namespace Platform.Domain.Wallets;

/// <summary>A read view of a wallet row, captured under lock or for a point-in-time query. Not the persisted entity - see Wallet.</summary>
public sealed record WalletSnapshot(
    Guid Id,
    Guid CustomerId,
    string Currency,
    Kobo BalanceKobo,
    WalletStatus Status,
    long Version);
