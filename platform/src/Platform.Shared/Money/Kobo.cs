namespace Platform.Shared.Money;

/// <summary>
/// An amount of Nigerian Naira, stored as an integer number of kobo (1 Naira = 100 kobo).
/// Never use float, double or decimal for money math; this type only wraps a long.
/// </summary>
public readonly record struct Kobo : IComparable<Kobo>
{
    public long Value { get; }

    private Kobo(long value) => Value = value;

    public static readonly Kobo Zero = new(0);

    public static Kobo FromKobo(long kobo)
    {
        if (kobo < 0) throw new ArgumentOutOfRangeException(nameof(kobo), "Kobo amount cannot be negative.");
        return new Kobo(kobo);
    }

    /// <summary>
    /// Allows a negative intermediate (e.g. debit deltas) where the caller is responsible for the sign rules.
    /// Use FromKobo for amounts that must be non-negative by construction (API inputs, stored balances).
    /// </summary>
    public static Kobo FromKoboUnchecked(long kobo) => new(kobo);

    /// <summary>
    /// Parses a decimal Naira string (e.g. "2500.00") from an API boundary. Rejects more than two decimal places,
    /// negative values and non-numeric input. This is the only place decimal Naira should be parsed.
    /// </summary>
    public static Kobo ParseNaira(string naira)
    {
        if (string.IsNullOrWhiteSpace(naira))
            throw new FormatException("Amount is required.");

        var trimmed = naira.Trim();
        var dotIndex = trimmed.IndexOf('.');
        if (dotIndex >= 0 && trimmed.Length - dotIndex - 1 > 2)
            throw new FormatException("Amount must not have more than two decimal places.");

        if (!decimal.TryParse(trimmed, System.Globalization.NumberStyles.AllowDecimalPoint | System.Globalization.NumberStyles.AllowLeadingSign,
                System.Globalization.CultureInfo.InvariantCulture, out var naira2))
            throw new FormatException("Amount is not a valid number.");

        if (naira2 < 0)
            throw new FormatException("Amount cannot be negative.");

        var koboDecimal = naira2 * 100m;
        if (koboDecimal != decimal.Truncate(koboDecimal))
            throw new FormatException("Amount must not have more than two decimal places.");

        return new Kobo((long)koboDecimal);
    }

    public bool IsPositive => Value > 0;
    public bool IsZero => Value == 0;

    public static Kobo operator +(Kobo a, Kobo b) => new(checked(a.Value + b.Value));
    public static Kobo operator -(Kobo a, Kobo b) => new(checked(a.Value - b.Value));
    public static bool operator >(Kobo a, Kobo b) => a.Value > b.Value;
    public static bool operator <(Kobo a, Kobo b) => a.Value < b.Value;
    public static bool operator >=(Kobo a, Kobo b) => a.Value >= b.Value;
    public static bool operator <=(Kobo a, Kobo b) => a.Value <= b.Value;

    public int CompareTo(Kobo other) => Value.CompareTo(other.Value);

    /// <summary>Formats as Naira with two decimal places, for display only - never for storage or math.</summary>
    public string ToNairaString() => (Value / 100m).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

    public override string ToString() => $"NGN {ToNairaString()}";
}
