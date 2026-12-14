using Platform.Shared.Errors;

namespace Platform.Api.Common;

public static class Ownership
{
    /// <summary>Section 8.2: a customer may only read or transfer from a wallet they own.</summary>
    public static void EnsureOwns(Guid callerCustomerId, Guid walletOwnerCustomerId)
    {
        if (callerCustomerId != walletOwnerCustomerId)
            throw new ForbiddenDomainException("You do not own this wallet.");
    }
}
