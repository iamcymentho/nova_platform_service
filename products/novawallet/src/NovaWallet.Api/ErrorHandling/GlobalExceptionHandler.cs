using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using NovaWallet.Infrastructure;

namespace NovaWallet.Api.ErrorHandling;

/// <summary>
/// Section 7.1 applied to NovaWallet: one IExceptionHandler, RFC 7807 Problem Details, no stack traces.
/// A PlatformApiException means the platform rejected or could not serve the request; NovaWallet maps
/// it into its own response rather than proxying the platform's body verbatim (section 2.2).
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var correlationId = httpContext.Request.Headers.TryGetValue("X-Correlation-Id", out var header)
            ? header.ToString()
            : httpContext.TraceIdentifier;

        var (statusCode, problemType, title, retryAfter) = exception switch
        {
            PlatformApiException platformEx => (platformEx.StatusCode, platformEx.ProblemType, platformEx.Message, platformEx.RetryAfterSeconds),
            TaskCanceledException or TimeoutException => (503, "dependency-unavailable", "The platform did not respond in time.", (int?)5),
            HttpRequestException => (503, "dependency-unavailable", "The platform is unavailable.", (int?)5),
            _ => (500, "internal-error", "An unexpected error occurred.", (int?)null)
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

        if (retryAfter is not null)
            httpContext.Response.Headers.RetryAfter = retryAfter.Value.ToString();

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }
}
