using Microsoft.AspNetCore.Authorization;
using Platform.Api.Authorization;
using Microsoft.AspNetCore.Mvc;
using Platform.Api.Common;
using Platform.Api.Services;
using Platform.Application.Contracts;

namespace Platform.Api.Controllers;

[ApiController]
[Authorize]
[Route("v1/wallets")]
public sealed class WalletsController(IWalletsService walletsService) : ApiControllerBase
{
    // ASSUMPTION (docs/ASSUMPTIONS.md): wallet creation isn't one of section 8.2's three listed scopes;
    // gated as wallet:transfer since it is a wallet-mutating action.
    [HttpPost]
    [Authorize(Policy = Scopes.WalletTransfer)]
    public async Task<ActionResult<CreateWalletResponse>> Create(CreateWalletRequest request, CancellationToken ct)
    {
        var walletId = await walletsService.CreateWalletAsync(request.CustomerId, ct);
        return Created($"/v1/wallets/{walletId}", new CreateWalletResponse(walletId));
    }

    [HttpGet("{walletId:guid}/balance")]
    [Authorize(Policy = Scopes.WalletRead)]
    public async Task<ActionResult<WalletBalanceResponse>> GetBalance(Guid walletId, CancellationToken ct)
    {
        var (wallet, asOf) = await walletsService.GetBalanceAsync(walletId, CallerCustomerId(), ct);
        return Ok(WalletBalanceResponse.From(wallet, asOf));
    }

    // ASSUMPTION: simulated inbound NIP credit is gated as wallet:transfer (it moves money into the wallet).
    [HttpPost("{walletId:guid}/credit")]
    [Authorize(Policy = Scopes.WalletTransfer)]
    public async Task<ActionResult<TransferResponse>> Credit(Guid walletId, CancellationToken ct)
    {
        var (rawBody, request) = await RequestBodyReader.ReadAsync<CreditWalletRequest>(Request, ct);
        var idempotencyKey = RequestBodyReader.RequireIdempotencyKey(Request);

        var outcome = await walletsService.CreditAsync(
            walletId, CallerCustomerId(), rawBody, request.AmountNaira, request.Reference, idempotencyKey, HttpContext.TraceIdentifier, ct);

        return TransferResponder.Respond(this, outcome);
    }

    [HttpGet("{walletId:guid}/statement")]
    [Authorize(Policy = Scopes.StatementRead)]
    public async Task<ActionResult<StatementResponse>> GetStatement(Guid walletId, [FromQuery] string? cursor, [FromQuery] int? pageSize, CancellationToken ct)
    {
        var page = await walletsService.GetStatementAsync(walletId, CallerCustomerId(), cursor, Math.Clamp(pageSize ?? 50, 1, 200), ct);
        return Ok(new StatementResponse(page.Entries.Select(JournalEntryResponse.From).ToList(), page.NextCursor, page.AsOf));
    }
}
