using MediatR;
using Platform.Domain.Transfers;
using Platform.Application.Ports;
using Platform.Domain.Rules;
using Platform.Shared.Money;

namespace Platform.Application.Transfers;

public sealed record ExecuteTransferCommand(
    Guid SourceWalletId,
    Guid DestinationWalletId,
    Kobo Amount,
    string? Reference,
    string IdempotencyKey,
    string PayloadHashHex,
    string CorrelationId,
    string Actor) : IRequest<TransferOutcome>;

public sealed class ExecuteTransferCommandHandler(ITransferExecutor executor) : IRequestHandler<ExecuteTransferCommand, TransferOutcome>
{
    public Task<TransferOutcome> Handle(ExecuteTransferCommand request, CancellationToken cancellationToken)
    {
        // Fail fast on cheap, DB-free checks before taking any lock (section 6.3 validates again under lock too).
        TransferRules.ValidateAmountPositive(request.Amount);
        TransferRules.ValidateDistinctWallets(request.SourceWalletId, request.DestinationWalletId);

        var executionRequest = new TransferExecutionRequest(
            request.SourceWalletId,
            request.DestinationWalletId,
            request.Amount,
            request.IdempotencyKey,
            request.PayloadHashHex,
            request.Reference,
            request.CorrelationId,
            request.Actor);

        return executor.ExecuteAsync(executionRequest, cancellationToken);
    }
}
