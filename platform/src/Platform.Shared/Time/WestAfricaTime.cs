namespace Platform.Shared.Time;

/// <summary>
/// Africa/Lagos is UTC+1 year round with no daylight saving. We use the fixed offset directly (section 6.4)
/// rather than a tzdb lookup, so behaviour does not depend on the OS time zone database being present.
/// </summary>
public static class WestAfricaTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(1);

    /// <summary>Returns the UTC instant corresponding to midnight WAT on the WAT calendar day containing <paramref name="utcNow"/>.</summary>
    public static DateTimeOffset MidnightTodayUtc(DateTimeOffset utcNow)
    {
        var watNow = utcNow.ToOffset(Offset);
        var watMidnight = new DateTimeOffset(watNow.Year, watNow.Month, watNow.Day, 0, 0, 0, Offset);
        return watMidnight.ToUniversalTime();
    }
}
