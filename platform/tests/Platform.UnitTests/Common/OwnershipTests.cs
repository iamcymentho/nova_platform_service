using Platform.Api.Common;
using Platform.Shared.Errors;

namespace Platform.UnitTests.Common;

/// <summary>Section 8.2: a customer may only read or transfer from a wallet they own.</summary>
public class OwnershipTests
{
    [Fact]
    public void EnsureOwns_throws_when_caller_is_not_the_wallet_owner()
    {
        var caller = Guid.NewGuid();
        var owner = Guid.NewGuid();

        Assert.Throws<ForbiddenDomainException>(() => Ownership.EnsureOwns(caller, owner));
    }

    [Fact]
    public void EnsureOwns_allows_the_wallet_owner()
    {
        var customerId = Guid.NewGuid();

        Ownership.EnsureOwns(customerId, customerId);
    }
}
