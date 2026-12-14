using Microsoft.AspNetCore.Mvc;
using Platform.Application.Contracts;
using Platform.Domain.Transfers;

namespace Platform.Api.Common;

/// <summary>Shared 201/200 + Idempotent-Replayed response shaping for both the transfer and credit endpoints (section 6.2).</summary>
public static class TransferResponder
{
    public static ActionResult<TransferResponse> Respond(ControllerBase controller, TransferOutcome outcome)
    {
        var response = TransferResponse.From(outcome);
        if (outcome.IsIdempotentReplay)
        {
            controller.Response.Headers["Idempotent-Replayed"] = "true";
            return controller.Ok(response);
        }
        return controller.Created($"/v1/transfers/{outcome.TransferId}", response);
    }
}
