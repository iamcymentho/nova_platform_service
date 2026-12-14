namespace Platform.Domain.Outbox;

/// <summary>
/// The outbox_messages table (section 5). The transfer transaction writes this row atomically with the
/// ledger state; the relay (Phase 2) is what actually publishes it to Kafka.
/// </summary>
public sealed class OutboxMessage
{
    public long Id { get; set; }
    public string Topic { get; set; } = string.Empty;
    public string MessageKey { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public short SchemaVersion { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}

public static class OutboxTopics
{
    public const string WalletTransferPostedV1 = "wallet.transfer.posted.v1";
    public const string WalletTransferPostedV1Dlq = "wallet.transfer.posted.v1.dlq";
}

/// <summary>Payload for wallet.transfer.posted.v1. IDs and amounts only - no names, phone numbers or account numbers (section 9).</summary>
public sealed record TransferPostedEventV1(
    short SchemaVersion,
    Guid TransferId,
    Guid SourceWalletId,
    Guid DestinationWalletId,
    long AmountKobo,
    DateTimeOffset PostedAt);
