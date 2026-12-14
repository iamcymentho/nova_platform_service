using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaWallet.Application;
using NovaWallet.Infrastructure.Contracts;

namespace NovaWallet.Api.Controllers;

[ApiController]
[Authorize]
[Route("v1/wallets")]
public sealed class WalletsController(INovaWalletService service) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<CreateWalletResponse>> Create(CreateWalletRequest request, CancellationToken ct)
    {
        var response = await service.CreateWalletAsync(request.CustomerId, ct);
        return Created($"/v1/wallets/{response.WalletId}", response);
    }

    [HttpGet("{walletId:guid}/balance")]
    public async Task<ActionResult<WalletBalanceResponse>> GetBalance(Guid walletId, CancellationToken ct) =>
        Ok(await service.GetBalanceAsync(walletId, ct));

    [HttpPost("{walletId:guid}/credit")]
    public async Task<ActionResult<TransferResponse>> Credit(Guid walletId, CreditWalletRequest request, CancellationToken ct)
    {
        var idempotencyKey = RequireIdempotencyKey();
        var (response, isReplay) = await service.CreditAsync(walletId, request.AmountNaira, request.Reference, idempotencyKey, ct);
        return Respond(response, isReplay);
    }

    [HttpGet("{walletId:guid}/statement")]
    public async Task<ActionResult<StatementResponse>> GetStatement(Guid walletId, [FromQuery] string? cursor, [FromQuery] int? pageSize, CancellationToken ct) =>
        Ok(await service.GetStatementAsync(walletId, cursor, Math.Clamp(pageSize ?? 50, 1, 200), ct));

    private string RequireIdempotencyKey()
    {
        if (!Request.Headers.TryGetValue("Idempotency-Key", out var value) || string.IsNullOrWhiteSpace(value))
            throw new BadHttpRequestException("Idempotency-Key header is required.");
        return value.ToString();
    }

    private ActionResult<TransferResponse> Respond(TransferResponse response, bool isReplay)
    {
        if (isReplay)
        {
            Response.Headers["Idempotent-Replayed"] = "true";
            return Ok(response);
        }
        return Created($"/v1/transfers/{response.TransferId}", response);
    }
}
