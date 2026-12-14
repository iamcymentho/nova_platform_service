using Microsoft.AspNetCore.Http;
using System.Net.Http.Headers;

namespace NovaWallet.Infrastructure.Http;

/// <summary>
/// Forwards the caller's own bearer token and correlation id to the platform. NovaWallet does not have
/// its own service identity in MVP - ASSUMPTION (docs/ASSUMPTIONS.md): the end user's token is reused
/// end-to-end rather than NovaWallet minting a service-to-service token.
/// </summary>
public sealed class AuthHeaderPropagationHandler(IHttpContextAccessor httpContextAccessor) : DelegatingHandler
{
    private const string CorrelationIdHeader = "X-Correlation-Id";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var inbound = httpContextAccessor.HttpContext?.Request;
        if (inbound is not null)
        {
            var authHeader = inbound.Headers.Authorization.ToString();
            if (!string.IsNullOrEmpty(authHeader) && AuthenticationHeaderValue.TryParse(authHeader, out var parsed))
                request.Headers.Authorization = parsed;

            if (inbound.Headers.TryGetValue(CorrelationIdHeader, out var correlationId))
                request.Headers.TryAddWithoutValidation(CorrelationIdHeader, correlationId.ToString());
        }

        return base.SendAsync(request, cancellationToken);
    }
}
