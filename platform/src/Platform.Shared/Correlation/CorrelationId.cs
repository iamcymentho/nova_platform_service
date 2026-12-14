namespace Platform.Shared.Correlation;

public static class CorrelationId
{
    public const string HeaderName = "X-Correlation-Id";

    public static string NewId() => Guid.NewGuid().ToString("n");
}
