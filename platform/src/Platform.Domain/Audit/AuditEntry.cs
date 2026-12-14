namespace Platform.Domain.Audit;

/// <summary>
/// The audit_log table (section 5). Append-only evidence: code must never update or delete these rows
/// (section 11.5). This is evidence, not a debugging log.
/// </summary>
public sealed class AuditEntry
{
    public long Id { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public long? BeforeKobo { get; set; }
    public long? AfterKobo { get; set; }
    public string Actor { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public static class AuditEntityTypes
{
    public const string Wallet = "wallet";
}
