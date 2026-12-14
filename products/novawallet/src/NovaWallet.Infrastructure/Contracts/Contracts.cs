namespace NovaWallet.Infrastructure.Contracts;

// NovaWallet's own contract for the platform's HTTP surface (section 12: shared contracts are
// versioned independently - this is a deliberate mirror of the platform's shapes, not a shared type).

public sealed record CreateWalletRequest(Guid CustomerId);
public sealed record CreateWalletResponse(Guid WalletId);

public sealed record WalletBalanceResponse(Guid WalletId, Guid CustomerId, string Currency, string BalanceNaira, long BalanceKobo, string Status, DateTimeOffset AsOf);

public sealed record CreditWalletRequest(string AmountNaira, string? Reference);

public sealed record TransferRequest(Guid SourceWalletId, Guid DestinationWalletId, string AmountNaira, string? Reference);

public sealed record TransferResponse(Guid TransferId, string Status, Guid SourceWalletId, Guid DestinationWalletId, long AmountKobo, string? Reference, DateTimeOffset CreatedAt);

public sealed record JournalEntryResponse(long Id, Guid TransferId, string Direction, long AmountKobo, DateTimeOffset CreatedAt);

public sealed record StatementResponse(IReadOnlyList<JournalEntryResponse> Entries, string? NextCursor, DateTimeOffset AsOf);
