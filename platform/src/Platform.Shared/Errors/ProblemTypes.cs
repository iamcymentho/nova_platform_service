namespace Platform.Shared.Errors;

/// <summary>
/// Stable Problem Details "type" identifiers. Section 12: these are stable identifiers and must never be renamed.
/// </summary>
public static class ProblemTypes
{
    public const string ValidationError = "validation-error";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not-found";
    public const string InsufficientFunds = "insufficient-funds";
    public const string DailyLimitExceeded = "daily-limit-exceeded";
    public const string WalletNotActive = "wallet-not-active";
    public const string IdempotencyKeyReused = "idempotency-key-reused";
    public const string IdempotencyRequestInProgress = "idempotency-request-in-progress";
    public const string ConcurrencyConflict = "concurrency-conflict";
    public const string RateLimitExceeded = "rate-limit-exceeded";
    public const string DependencyUnavailable = "dependency-unavailable";
    public const string InternalError = "internal-error";

    /// <summary>Fixed mapping from problem type to status code (section 7.1), used to replay a stored rejection.</summary>
    public static int StatusCodeFor(string problemType) => problemType switch
    {
        ValidationError => 400,
        Unauthorized => 401,
        Forbidden => 403,
        NotFound => 404,
        InsufficientFunds or DailyLimitExceeded or WalletNotActive or IdempotencyKeyReused => 422,
        IdempotencyRequestInProgress or ConcurrencyConflict => 409,
        RateLimitExceeded => 429,
        DependencyUnavailable => 503,
        _ => 500
    };
}
