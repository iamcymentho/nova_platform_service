using Microsoft.AspNetCore.Mvc;
using Platform.Api.Identity;

namespace Platform.Api.Controllers;

/// <summary>STUB: dev-only mock OIDC token issuance (section 8.1). Never use in production.</summary>
[ApiController]
[Route("dev/identity")]
public sealed class DevIdentityController(DevTokenService tokenService) : ControllerBase
{
    [HttpPost("token")]
    public ActionResult<TokenResponse> IssueToken(IssueTokenRequest request)
    {
        var tokens = tokenService.IssueInitialTokens(request.CustomerId, request.Role, request.Scope, request.KycTier);
        return Ok(new TokenResponse(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresInSeconds));
    }

    [HttpPost("token/refresh")]
    public ActionResult<TokenResponse> Refresh(RefreshTokenRequest request)
    {
        var tokens = tokenService.RedeemRefreshToken(request.RefreshToken);
        return tokens is null
            ? Problem(statusCode: 401, title: "Refresh token is invalid, reused, or revoked.")
            : Ok(new TokenResponse(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresInSeconds));
    }
}
