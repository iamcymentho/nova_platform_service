using Microsoft.AspNetCore.Mvc;
using Platform.Shared.Errors;

namespace Platform.Api.Controllers;

/// <summary>Keeps the claim-parsing boilerplate (sub -> caller's customer id) out of every controller action.</summary>
public abstract class ApiControllerBase : ControllerBase
{
    protected Guid CallerCustomerId()
    {
        var sub = User.FindFirst("sub")?.Value;
        if (sub is null || !Guid.TryParse(sub, out var customerId))
            throw new UnauthorizedDomainException("Token is missing a valid sub claim.");
        return customerId;
    }
}
