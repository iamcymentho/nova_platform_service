using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Platform.Api.Identity;

namespace Platform.Api.Controllers;

/// <summary>
/// STUB: minimal OIDC discovery + JWKS so NovaWallet (a separate process) can validate tokens issued by
/// this dev mock OIDC issuer without sharing the RSA key object in-process. A real identity provider
/// serves these same well-known paths; production must replace DevTokenService entirely (section 8.1).
/// </summary>
[ApiController]
public sealed class DevIdentityDiscoveryController(DevRsaKeyProvider keyProvider) : ControllerBase
{
    [HttpGet("/.well-known/openid-configuration")]
    public IActionResult Discovery()
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        return Ok(new
        {
            issuer = DevTokenService.Issuer,
            jwks_uri = $"{baseUrl}/.well-known/jwks.json",
            token_endpoint = $"{baseUrl}/dev/identity/token",
            id_token_signing_alg_values_supported = new[] { "RS256" }
        });
    }

    [HttpGet("/.well-known/jwks.json")]
    public IActionResult Jwks()
    {
        var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(keyProvider.SigningKey);
        jwk.Use = "sig";
        jwk.Alg = SecurityAlgorithms.RsaSha256;
        return Ok(new { keys = new[] { jwk } });
    }
}
