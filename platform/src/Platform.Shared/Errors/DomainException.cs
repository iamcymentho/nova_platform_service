namespace Platform.Shared.Errors;

/// <summary>
/// Base type for the fixed set of domain exceptions the global error handler (section 7.1) maps to a status code
/// and a stable Problem Details type. Never throw a raw Exception for an expected business rejection.
/// </summary>
public abstract class DomainException : Exception
{
    public abstract string ProblemType { get; }
    public abstract int StatusCode { get; }

    protected DomainException(string message) : base(message) { }
}

public sealed class ValidationFailedException(string message, IReadOnlyDictionary<string, string[]> errors) : DomainException(message)
{
    public override string ProblemType => ProblemTypes.ValidationError;
    public override int StatusCode => 400;
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}

public sealed class UnauthorizedDomainException(string message = "Missing or invalid token.") : DomainException(message)
{
    public override string ProblemType => ProblemTypes.Unauthorized;
    public override int StatusCode => 401;
}

public sealed class ForbiddenDomainException(string message = "Not allowed to access this resource.") : DomainException(message)
{
    public override string ProblemType => ProblemTypes.Forbidden;
    public override int StatusCode => 403;
}

public sealed class NotFoundDomainException(string message) : DomainException(message)
{
    public override string ProblemType => ProblemTypes.NotFound;
    public override int StatusCode => 404;
}

public sealed class InsufficientFundsException(string message = "Source wallet balance is insufficient.") : DomainException(message)
{
    public override string ProblemType => ProblemTypes.InsufficientFunds;
    public override int StatusCode => 422;
}

public sealed class DailyLimitExceededException(string message = "Daily outbound transfer limit exceeded.") : DomainException(message)
{
    public override string ProblemType => ProblemTypes.DailyLimitExceeded;
    public override int StatusCode => 422;
}

public sealed class WalletNotActiveException(string message = "Wallet is not active.") : DomainException(message)
{
    public override string ProblemType => ProblemTypes.WalletNotActive;
    public override int StatusCode => 422;
}

public sealed class IdempotencyKeyReusedException(string message = "Idempotency key was reused with a different request body.") : DomainException(message)
{
    public override string ProblemType => ProblemTypes.IdempotencyKeyReused;
    public override int StatusCode => 422;
}

public sealed class IdempotencyRequestInProgressException(string message = "A request with this idempotency key is already in progress.") : DomainException(message)
{
    public override string ProblemType => ProblemTypes.IdempotencyRequestInProgress;
    public override int StatusCode => 409;
    public int RetryAfterSeconds { get; init; } = 1;
}

public sealed class ConcurrencyConflictException(string message = "Could not complete the operation due to a concurrency conflict.") : DomainException(message)
{
    public override string ProblemType => ProblemTypes.ConcurrencyConflict;
    public override int StatusCode => 409;
}

public sealed class RateLimitExceededException(string message = "Rate limit exceeded.") : DomainException(message)
{
    public override string ProblemType => ProblemTypes.RateLimitExceeded;
    public override int StatusCode => 429;
    public int RetryAfterSeconds { get; init; } = 1;
}

public sealed class DependencyUnavailableException(string message = "A dependency is unavailable.") : DomainException(message)
{
    public override string ProblemType => ProblemTypes.DependencyUnavailable;
    public override int StatusCode => 503;
    public int RetryAfterSeconds { get; init; } = 5;
}

/// <summary>
/// Replays a previously stored rejection (section 6.2: "previous attempt REJECTED -> return the stored
/// rejection with its original status. Do not re-run the rules.") without recomputing which concrete
/// DomainException it was.
/// </summary>
public sealed class ReplayedRejectionException(string problemType, int statusCode, string message) : DomainException(message)
{
    public override string ProblemType => problemType;
    public override int StatusCode => statusCode;
}
