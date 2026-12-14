namespace Platform.Domain.Wallets;

/// <summary>The wallets table (section 5). The persisted aggregate - Infrastructure maps this directly, no shadow "WalletEntity".</summary>
public sealed class Wallet
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public string Currency { get; set; } = "NGN";
    public long BalanceKobo { get; set; }
    public string Status { get; set; } = "ACTIVE";
    public long Version { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
