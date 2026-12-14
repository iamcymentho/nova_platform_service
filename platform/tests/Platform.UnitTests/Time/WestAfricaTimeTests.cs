using Platform.Shared.Time;

namespace Platform.UnitTests.Time;

public class WestAfricaTimeTests
{
    [Fact]
    public void MidnightTodayUtc_returns_23_00_utc_the_previous_day()
    {
        // 2026-03-10 10:30 UTC is 2026-03-10 11:30 WAT (UTC+1), so WAT midnight is 2026-03-09 23:00 UTC.
        var utcNow = new DateTimeOffset(2026, 3, 10, 10, 30, 0, TimeSpan.Zero);

        var midnight = WestAfricaTime.MidnightTodayUtc(utcNow);

        Assert.Equal(new DateTimeOffset(2026, 3, 9, 23, 0, 0, TimeSpan.Zero), midnight);
    }

    [Fact]
    public void MidnightTodayUtc_just_after_boundary_stays_on_same_wat_day()
    {
        // 2026-03-09 23:00:00 UTC is exactly 2026-03-10 00:00 WAT - the first instant of the new WAT day.
        var utcNow = new DateTimeOffset(2026, 3, 9, 23, 0, 0, TimeSpan.Zero);

        var midnight = WestAfricaTime.MidnightTodayUtc(utcNow);

        Assert.Equal(utcNow, midnight);
    }

    [Fact]
    public void MidnightTodayUtc_just_before_boundary_stays_on_previous_wat_day()
    {
        // One tick before the boundary is still the previous WAT day.
        var utcNow = new DateTimeOffset(2026, 3, 9, 22, 59, 59, TimeSpan.Zero);

        var midnight = WestAfricaTime.MidnightTodayUtc(utcNow);

        Assert.Equal(new DateTimeOffset(2026, 3, 8, 23, 0, 0, TimeSpan.Zero), midnight);
    }

    [Fact]
    public void Offset_is_fixed_one_hour_no_dst()
    {
        Assert.Equal(TimeSpan.FromHours(1), WestAfricaTime.Offset);
    }
}
