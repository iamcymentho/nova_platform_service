namespace Platform.Shared.Time;

/// <summary>Abstraction over "now", so the midnight-WAT boundary and other time logic can be unit tested.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
