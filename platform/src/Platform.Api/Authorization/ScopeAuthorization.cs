using Microsoft.AspNetCore.Authorization;

namespace Platform.Api.Authorization;

/// <summary>
/// Section 8.2: scopes gate each endpoint (wallet:transfer, wallet:read, statement:read). The access
/// token's "scope" claim is a single space-separated string, as issued by DevTokenService - this
/// requirement checks the needed scope is one of the space-separated values, not an exact match.
/// </summary>
public static class Scopes
{
    public const string WalletRead = "wallet:read";
    public const string WalletTransfer = "wallet:transfer";
    public const string StatementRead = "statement:read";
}

public sealed class ScopeRequirement(string scope) : IAuthorizationRequirement
{
    public string Scope { get; } = scope;
}

public sealed class ScopeAuthorizationHandler : AuthorizationHandler<ScopeRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ScopeRequirement requirement)
    {
        var scopeClaim = context.User.FindFirst("scope")?.Value;
        if (scopeClaim is not null && scopeClaim.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(requirement.Scope))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}

public static class ScopePolicies
{
    public static void AddScopePolicies(this AuthorizationOptions options)
    {
        options.AddPolicy(Scopes.WalletRead, p => p.Requirements.Add(new ScopeRequirement(Scopes.WalletRead)));
        options.AddPolicy(Scopes.WalletTransfer, p => p.Requirements.Add(new ScopeRequirement(Scopes.WalletTransfer)));
        options.AddPolicy(Scopes.StatementRead, p => p.Requirements.Add(new ScopeRequirement(Scopes.StatementRead)));
    }
}
