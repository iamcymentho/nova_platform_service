namespace Platform.Domain.Wallets;

/// <summary>
/// System wallets seeded by migration (section 6: every movement must be double-entry, including a
/// simulated inbound NIP credit, so a credit is modelled as a transfer from this clearing wallet).
/// It is pre-funded with a very large balance at seed time; see docs/ASSUMPTIONS.md.
/// </summary>
public static class WellKnownWallets
{
    public static readonly Guid NipInboundClearingWalletId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public static readonly Guid NipInboundClearingCustomerId = Guid.Parse("00000000-0000-0000-0000-00000000000c");
}
