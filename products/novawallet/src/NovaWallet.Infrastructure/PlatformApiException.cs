namespace NovaWallet.Infrastructure;

/// <summary>
/// A Problem Details error returned by the platform. Section 2.2: NovaWallet owns its own product-level
/// responses and maps platform errors into them rather than returning the platform's response verbatim.
/// </summary>
public sealed class PlatformApiException(int statusCode, string problemType, string title, int? retryAfterSeconds)
    : Exception(title)
{
    public int StatusCode { get; } = statusCode;
    public string ProblemType { get; } = problemType;
    public int? RetryAfterSeconds { get; } = retryAfterSeconds;
}
