using MediatR;
using Platform.Domain.Transfers;
using Platform.Domain.Wallets;
using Platform.Application.Ports;
using Platform.Shared.Money;

namespace Platform.Application.Wallets;

/// <summary>
/// Simulates an inbound NIP credit (section 2.2). Modelled as a transfer from the NIP inbound clearing
/// wallet so the double-entry invariant (section 4.3) still holds - a credit is never a single journal row.
/// </summary>
public sealed record CreditWalletCommand(
    Guid WalletId,
    Kobo Amount,
    string? Reference,
    string IdempotencyKey,
    string PayloadHashHex,
    string CorrelationId) : IRequest<TransferOutcome>;

public sealed class CreditWalletCommandHandler(ITransferExecutor executor) : IRequestHandler<CreditWalletCommand, TransferOutcome>
{
    public Task<TransferOutcome> Handle(CreditWalletCommand request, CancellationToken cancellationToken)
    {
        var executionRequest = new TransferExecutionRequest(
            WellKnownWallets.NipInboundClearingWalletId,
            request.WalletId,
            request.Amount,
            request.IdempotencyKey,
            request.PayloadHashHex,
            request.Reference,
            request.CorrelationId,
            Actor: "nip-mock-adapter");

        return executor.ExecuteAsync(executionRequest, cancellationToken);
    }
}
