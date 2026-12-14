using Platform.Domain.Transfers;
using Platform.Domain.Wallets;

namespace Platform.Application.Contracts;

public sealed record CreateWalletRequest(Guid CustomerId);
public sealed record CreateWalletResponse(Guid WalletId);

public sealed record WalletBalanceResponse(Guid WalletId, Guid CustomerId, string Currency, string BalanceNaira, long BalanceKobo, string Status, DateTimeOffset AsOf)
{
    public static WalletBalanceResponse From(WalletSnapshot wallet, DateTimeOffset asOf) => new(
        wallet.Id, wallet.CustomerId, wallet.Currency, wallet.BalanceKobo.ToNairaString(), wallet.BalanceKobo.Value, wallet.Status.ToString(), asOf);
}

public sealed record CreditWalletRequest(string AmountNaira, string? Reference);

public sealed record TransferRequest(Guid SourceWalletId, Guid DestinationWalletId, string AmountNaira, string? Reference);

public sealed record TransferResponse(Guid TransferId, string Status, Guid SourceWalletId, Guid DestinationWalletId, long AmountKobo, string? Reference, DateTimeOffset CreatedAt)
{
    public static TransferResponse From(TransferOutcome outcome) => new(
        outcome.TransferId, outcome.Status.ToString(), outcome.SourceWalletId, outcome.DestinationWalletId,
        outcome.AmountKobo, outcome.Reference, outcome.CreatedAt);
}

public sealed record JournalEntryResponse(long Id, Guid TransferId, string Direction, long AmountKobo, DateTimeOffset CreatedAt)
{
    public static JournalEntryResponse From(JournalEntryView view) => new(view.Id, view.TransferId, view.Direction.ToString(), view.AmountKobo, view.CreatedAt);
}

public sealed record StatementResponse(IReadOnlyList<JournalEntryResponse> Entries, string? NextCursor, DateTimeOffset AsOf);
