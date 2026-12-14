using MediatR;
using Platform.Api.Common;
using Platform.Application.Ports;
using Platform.Application.Transfers;
using Platform.Domain.Transfers;
using Platform.Shared.Errors;
using Platform.Shared.Idempotency;

namespace Platform.Api.Services;

/// <summary>Orchestrates the transfer use case; the controller only translates HTTP in/out.</summary>
public sealed class TransfersService(ISender sender, IWalletRepository wallets, ILogger<TransfersService> logger) : ITransfersService
{
    // Section 8.2: transfers above NGN 100,000 require a step_up claim. "New beneficiary" is not checked -
    // ASSUMPTION (docs/ASSUMPTIONS.md): there is no beneficiaries table in MVP; that half is Designed only.
    private const long StepUpThresholdKobo = 10_000_000;

    public async Task<TransferOutcome> CreateTransferAsync(
        Guid callerCustomerId, Guid sourceWalletId, Guid destinationWalletId, string amountNaira,
        string? reference, string rawBody, string idempotencyKey, string correlationId, bool hasStepUpClaim, CancellationToken ct)
    {
        try
        {
            var sourceWallet = await wallets.GetByIdAsync(sourceWalletId, ct)
                ?? throw new NotFoundDomainException($"Wallet {sourceWalletId} was not found.");
            Ownership.EnsureOwns(callerCustomerId, sourceWallet.CustomerId);

            var amount = AmountParser.ParseNaira(amountNaira);
            if (amount.Value > StepUpThresholdKobo && !hasStepUpClaim)
                throw new ForbiddenDomainException("Step-up authentication is required for transfers above NGN 100,000.00.");

            var payloadHash = PayloadHasher.ComputeHashHex(rawBody);

            var command = new ExecuteTransferCommand(
                sourceWalletId, destinationWalletId, amount, reference, idempotencyKey, payloadHash, correlationId, callerCustomerId.ToString());

            return await sender.Send(command, ct);
        }
        catch (Exception ex) when (LogAndContinue(ex, sourceWalletId, destinationWalletId))
        {
            throw;
        }
    }

    /// <summary>Logs only unexpected failures; DomainException is an expected rejection already handled globally.</summary>
    private bool LogAndContinue(Exception ex, Guid sourceWalletId, Guid destinationWalletId)
    {
        if (ex is not DomainException)
            logger.LogError(ex, "Failed to execute transfer from {SourceWalletId} to {DestinationWalletId}", sourceWalletId, destinationWalletId);
        return false;
    }
}
