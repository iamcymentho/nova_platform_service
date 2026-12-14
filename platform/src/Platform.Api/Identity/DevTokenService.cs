using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace Platform.Api.Identity;

public sealed record IssuedTokens(string AccessToken, string RefreshToken, int ExpiresInSeconds);

/// <summary>
/// STUB: dev-only mock OIDC token issuer (section 8.1). Issues RS256 access tokens (10 minute lifetime)
/// and opaque refresh tokens with rotation and reuse detection. Refresh token hashes are kept in an
/// in-process store for this session - ASSUMPTION (docs/ASSUMPTIONS.md): production, and later dev
/// builds, should use Redis or Postgres per section 8.1 so it survives a restart and works across
/// instances; a single local process is enough to demonstrate rotation/reuse detection today.
/// Production must replace this whole class with a managed identity provider (Entra ID).
/// </summary>
public sealed class DevTokenService(DevRsaKeyProvider keyProvider)
{
    public const string Issuer = "https://novapay.dev/identity";
    public const string Audience = "novapay-platform";
    private static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(10);

    // key: refresh token hash -> chain record. A chain models one continuous "login session" of rotations.
    private readonly ConcurrentDictionary<string, RefreshRecord> _refreshTokens = new();

    private sealed record RefreshRecord(string ChainId, Guid CustomerId, string Role, string Scope, short KycTier, bool Used);

    public IssuedTokens IssueInitialTokens(Guid customerId, string role, string scope, short kycTier)
    {
        var chainId = Guid.NewGuid().ToString("n");
        var accessToken = CreateAccessToken(customerId, role, scope, kycTier);
        var refreshToken = CreateRefreshToken(chainId, customerId, role, scope, kycTier);
        return new IssuedTokens(accessToken, refreshToken, (int)AccessTokenLifetime.TotalSeconds);
    }

    /// <summary>
    /// Rotation + reuse detection: a refresh token can be redeemed exactly once. Redeeming an already-used
    /// token revokes the whole chain (every token issued from the same original login), since it implies
    /// the refresh token was stolen and used by someone else after the legitimate client already rotated it.
    /// </summary>
    public IssuedTokens? RedeemRefreshToken(string refreshToken)
    {
        var hash = Hash(refreshToken);
        if (!_refreshTokens.TryGetValue(hash, out var record))
            return null;

        if (record.Used)
        {
            RevokeChain(record.ChainId);
            return null;
        }

        _refreshTokens[hash] = record with { Used = true };

        var accessToken = CreateAccessToken(record.CustomerId, record.Role, record.Scope, record.KycTier);
        var newRefreshToken = CreateRefreshToken(record.ChainId, record.CustomerId, record.Role, record.Scope, record.KycTier);
        return new IssuedTokens(accessToken, newRefreshToken, (int)AccessTokenLifetime.TotalSeconds);
    }

    private void RevokeChain(string chainId)
    {
        foreach (var (key, value) in _refreshTokens)
        {
            if (value.ChainId == chainId)
                _refreshTokens.TryRemove(key, out _);
        }
    }

    private string CreateRefreshToken(string chainId, Guid customerId, string role, string scope, short kycTier)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        _refreshTokens[Hash(token)] = new RefreshRecord(chainId, customerId, role, scope, kycTier, Used: false);
        return token;
    }

    private string CreateAccessToken(Guid customerId, string role, string scope, short kycTier)
    {
        var now = DateTime.UtcNow;
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, customerId.ToString()),
            new Claim("scope", scope),
            new Claim("role", role),
            new Claim("kyc_tier", kycTier.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var credentials = new SigningCredentials(keyProvider.SigningKey, SecurityAlgorithms.RsaSha256);
        var token = new JwtSecurityToken(Issuer, Audience, claims, now, now.Add(AccessTokenLifetime), credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
}
