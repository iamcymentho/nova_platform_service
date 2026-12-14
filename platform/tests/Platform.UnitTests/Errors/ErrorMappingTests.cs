using Platform.Shared.Errors;

namespace Platform.UnitTests.Errors;

/// <summary>Section 7.1's table: every DomainException must map to its documented status and a type that
/// round-trips through ProblemTypes.StatusCodeFor (used to replay a stored rejection without re-deriving it).</summary>
public class ErrorMappingTests
{
    public static IEnumerable<object[]> ExceptionsAndExpectedStatus()
    {
        yield return [new ValidationFailedException("x", new Dictionary<string, string[]>()), 400, ProblemTypes.ValidationError];
        yield return [new UnauthorizedDomainException(), 401, ProblemTypes.Unauthorized];
        yield return [new ForbiddenDomainException(), 403, ProblemTypes.Forbidden];
        yield return [new NotFoundDomainException("x"), 404, ProblemTypes.NotFound];
        yield return [new InsufficientFundsException(), 422, ProblemTypes.InsufficientFunds];
        yield return [new DailyLimitExceededException(), 422, ProblemTypes.DailyLimitExceeded];
        yield return [new WalletNotActiveException(), 422, ProblemTypes.WalletNotActive];
        yield return [new IdempotencyKeyReusedException(), 422, ProblemTypes.IdempotencyKeyReused];
        yield return [new IdempotencyRequestInProgressException(), 409, ProblemTypes.IdempotencyRequestInProgress];
        yield return [new ConcurrencyConflictException(), 409, ProblemTypes.ConcurrencyConflict];
        yield return [new RateLimitExceededException(), 429, ProblemTypes.RateLimitExceeded];
        yield return [new DependencyUnavailableException(), 503, ProblemTypes.DependencyUnavailable];
    }

    [Theory]
    [MemberData(nameof(ExceptionsAndExpectedStatus))]
    public void Exception_carries_the_documented_status_and_problem_type(DomainException exception, int expectedStatus, string expectedType)
    {
        Assert.Equal(expectedStatus, exception.StatusCode);
        Assert.Equal(expectedType, exception.ProblemType);
    }

    [Theory]
    [MemberData(nameof(ExceptionsAndExpectedStatus))]
    public void ProblemTypes_StatusCodeFor_agrees_with_the_exceptions_own_status(DomainException exception, int expectedStatus, string _)
    {
        Assert.Equal(expectedStatus, ProblemTypes.StatusCodeFor(exception.ProblemType));
    }

    [Fact]
    public void Unknown_problem_type_maps_to_500()
    {
        Assert.Equal(500, ProblemTypes.StatusCodeFor("something-nobody-ever-heard-of"));
    }

    [Fact]
    public void ReplayedRejectionException_carries_whatever_type_and_status_it_is_given()
    {
        var replayed = new ReplayedRejectionException(ProblemTypes.InsufficientFunds, 422, "replayed");

        Assert.Equal(ProblemTypes.InsufficientFunds, replayed.ProblemType);
        Assert.Equal(422, replayed.StatusCode);
    }

    [Fact]
    public void RetryAfterSeconds_defaults_are_set_on_the_exceptions_that_carry_them()
    {
        Assert.Equal(1, new IdempotencyRequestInProgressException().RetryAfterSeconds);
        Assert.Equal(1, new RateLimitExceededException().RetryAfterSeconds);
        Assert.Equal(5, new DependencyUnavailableException().RetryAfterSeconds);
    }
}
