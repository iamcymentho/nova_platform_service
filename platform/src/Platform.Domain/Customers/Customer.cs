namespace Platform.Domain.Customers;

/// <summary>The customers table (section 5). BVN/NIN are never stored in plain text (section 9).</summary>
public sealed class Customer
{
    public Guid Id { get; set; }
    public short KycTier { get; set; }
    public byte[]? BvnHash { get; set; }
    public byte[]? BvnEncrypted { get; set; }
    public byte[]? NinHash { get; set; }
    public byte[]? NinEncrypted { get; set; }
    public string Status { get; set; } = "ACTIVE";
    public DateTimeOffset CreatedAt { get; set; }
}
