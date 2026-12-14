using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaWallet.Application;
using NovaWallet.Infrastructure.Contracts;

namespace NovaWallet.Api.Controllers;

[ApiController]
[Authorize]
[Route("v1/transfers")]
public sealed class TransfersController(INovaWalletService service) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<TransferResponse>> Create(TransferRequest request, CancellationToken ct)
    {
        if (!Request.Headers.TryGetValue("Idempotency-Key", out var idempotencyKey) || string.IsNullOrWhiteSpace(idempotencyKey))
            throw new BadHttpRequestException("Idempotency-Key header is required.");

        var (response, isReplay) = await service.TransferAsync(
            request.SourceWalletId, request.DestinationWalletId, request.AmountNaira, request.Reference, idempotencyKey!, ct);

        if (isReplay)
        {
            Response.Headers["Idempotent-Replayed"] = "true";
            return Ok(response);
        }
        return Created($"/v1/transfers/{response.TransferId}", response);
    }
}
