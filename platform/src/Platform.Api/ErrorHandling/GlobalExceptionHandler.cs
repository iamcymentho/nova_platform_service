using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Platform.Shared.Correlation;
using Platform.Shared.Errors;

namespace Platform.Api.ErrorHandling;

/// <summary>
/// Section 7.1: one IExceptionHandler converts every unhandled exception to RFC 7807 Problem Details.
/// Never returns stack traces, SQL text or connection strings.
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var correlationId = httpContext.Request.Headers.TryGetValue(CorrelationId.HeaderName, out var header)
            ? header.ToString()
            : httpContext.TraceIdentifier;

        var (statusCode, problemType, title, retryAfter) = exception switch
        {
            DomainException domainException => (
                domainException.StatusCode,
                domainException.ProblemType,
                domainException.Message,
                RetryAfterOf(domainException)),
            _ => (500, ProblemTypes.InternalError, "An unexpected error occurred.", (int?)null)
        };

        if (statusCode >= 500)
            logger.LogError(exception, "Unhandled exception. correlationId={CorrelationId} traceId={TraceId}", correlationId, httpContext.TraceIdentifier);
        else
            logger.LogWarning("Request rejected: {ProblemType} ({StatusCode}). correlationId={CorrelationId}", problemType, statusCode, correlationId);

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Type = $"https://novapay.example/problems/{problemType}",
            Title = title,
            Extensions =
            {
                ["traceId"] = httpContext.TraceIdentifier,
                ["correlationId"] = correlationId
            }
        };

        if (exception is ValidationFailedException validationFailed)
            problemDetails.Extensions["errors"] = validationFailed.Errors;

        if (retryAfter is not null)
            httpContext.Response.Headers.RetryAfter = retryAfter.Value.ToString();

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }

    private static int? RetryAfterOf(DomainException exception) => exception switch
    {
        IdempotencyRequestInProgressException e => e.RetryAfterSeconds,
        RateLimitExceededException e => e.RetryAfterSeconds,
        DependencyUnavailableException e => e.RetryAfterSeconds,
        _ => null
    };
}
