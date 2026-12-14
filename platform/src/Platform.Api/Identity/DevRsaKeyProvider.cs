using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace Platform.Api.Identity;

/// <summary>
/// STUB: dev-only mock OIDC signing key, generated fresh at process startup (section 8.1).
/// Production must use a managed identity provider (Entra ID, per section 3) - never this class.
/// </summary>
public sealed class DevRsaKeyProvider
{
    private readonly RSA _rsa = RSA.Create(2048);

    public RsaSecurityKey SigningKey => new(_rsa) { KeyId = "dev-key-1" };
}
