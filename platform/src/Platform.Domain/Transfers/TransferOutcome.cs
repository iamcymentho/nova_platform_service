namespace Platform.Domain.Transfers;

/// <summary>Result of executing or replaying a transfer. Not the persisted entity - see Transfer.</summary>
public sealed record TransferOutcome(
    Guid TransferId,
    TransferStatus Status,
    DateTimeOffset CreatedAt,
    Guid SourceWalletId,
    Guid DestinationWalletId,
    long AmountKobo,
    string? Reference,
    bool IsIdempotentReplay);

/// <summary>A read view of a journal_entries row. Not the persisted entity - see JournalEntry.</summary>
public sealed record JournalEntryView(
    long Id,
    Guid TransferId,
    Guid WalletId,
    JournalDirection Direction,
    long AmountKobo,
    DateTimeOffset CreatedAt);
