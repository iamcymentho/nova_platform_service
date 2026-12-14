using Platform.Domain.Transfers;

namespace Platform.Api.Services;

public interface ITransfersService
{
    Task<TransferOutcome> CreateTransferAsync(
        Guid callerCustomerId, Guid sourceWalletId, Guid destinationWalletId, string amountNaira,
        string? reference, string rawBody, string idempotencyKey, string correlationId, bool hasStepUpClaim, CancellationToken ct);
}
