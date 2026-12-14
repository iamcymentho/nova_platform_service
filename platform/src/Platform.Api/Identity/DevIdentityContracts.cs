namespace Platform.Api.Identity;

public sealed record IssueTokenRequest(Guid CustomerId, string Role = "customer", string Scope = "wallet:read wallet:transfer statement:read", short KycTier = 1);
public sealed record RefreshTokenRequest(string RefreshToken);
public sealed record TokenResponse(string AccessToken, string RefreshToken, int ExpiresInSeconds, string TokenType = "Bearer");
