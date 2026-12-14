namespace Platform.Domain.Transfers;

/// <summary>The journal_entries table (section 5). Append-only: never updated or deleted once written.</summary>
public sealed class JournalEntry
{
    public long Id { get; set; }
    public Guid TransferId { get; set; }
    public Guid WalletId { get; set; }
    public string Direction { get; set; } = "DR";
    public long AmountKobo { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
