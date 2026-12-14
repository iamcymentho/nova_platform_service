namespace Platform.Domain.Transfers;

/// <summary>The transfers table (section 5).</summary>
public sealed class Transfer
{
    public Guid Id { get; set; }
    public Guid SourceWalletId { get; set; }
    public Guid DestinationWalletId { get; set; }
    public long AmountKobo { get; set; }
    public string Status { get; set; } = "PENDING";
    public string IdempotencyKey { get; set; } = string.Empty;
    public byte[] PayloadHash { get; set; } = [];
    public string? Reference { get; set; }
    public Guid? ReversalOf { get; set; }

    /// <summary>
    /// ASSUMPTION (docs/ASSUMPTIONS.md): extends the section 5 schema. Stores the Problem Details "type"
    /// for a REJECTED transfer so a replayed idempotency key can return "its original status" (section 6.2)
    /// without re-running the business rules.
    /// </summary>
    public string? RejectionProblemType { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
