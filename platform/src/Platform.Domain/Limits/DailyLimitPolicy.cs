using Platform.Shared.Money;

namespace Platform.Domain.Limits;

/// <summary>
/// Section 2.1: daily outbound limit is built for MVP; other risk rules are stubbed.
/// The limit amount is configuration-driven with this value as the documented default.
/// </summary>
public static class DailyLimitPolicy
{
    public const long DefaultDailyLimitKobo = 50_000_000; // NGN 500,000.00

    public static Kobo DefaultDailyLimit => Kobo.FromKobo(DefaultDailyLimitKobo);
}

/// <summary>STUB: other risk rules (velocity, device, sanctions-linked limits) are not evaluated in MVP.</summary>
public static class OtherRiskRules
{
    // STUB: no additional rule evaluation in MVP. See docs/ROADMAP.md.
}
