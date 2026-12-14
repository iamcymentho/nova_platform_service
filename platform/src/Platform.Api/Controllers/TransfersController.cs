using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Platform.Api.Authorization;
using Platform.Api.Common;
using Platform.Api.Services;
using Platform.Application.Contracts;

namespace Platform.Api.Controllers;

[ApiController]
[Authorize]
[Route("v1/transfers")]
public sealed class TransfersController(ITransfersService transfersService) : ApiControllerBase
{
    [HttpPost]
    [Authorize(Policy = Scopes.WalletTransfer)]
    public async Task<ActionResult<TransferResponse>> Create(CancellationToken ct)
    {
        var (rawBody, request) = await RequestBodyReader.ReadAsync<TransferRequest>(Request, ct);
        var idempotencyKey = RequestBodyReader.RequireIdempotencyKey(Request);

        var hasStepUpClaim = User.HasClaim(c => c.Type == "step_up");
        var outcome = await transfersService.CreateTransferAsync(
            CallerCustomerId(), request.SourceWalletId, request.DestinationWalletId, request.AmountNaira,
            request.Reference, rawBody, idempotencyKey, HttpContext.TraceIdentifier, hasStepUpClaim, ct);

        return TransferResponder.Respond(this, outcome);
    }
}
