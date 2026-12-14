using MediatR;
using Platform.Api.Common;
using Platform.Application.Ports;
using Platform.Application.Statements;
using Platform.Application.Wallets;
using Platform.Domain.Transfers;
using Platform.Domain.Wallets;
using Platform.Shared.Errors;
using Platform.Shared.Idempotency;

namespace Platform.Api.Services;

/// <summary>
/// Orchestrates the wallet use cases: fetch/ownership checks, input parsing and the MediatR dispatch.
/// Controllers stay thin and only translate HTTP in/out; this is where the business flow lives.
/// </summary>
public sealed class WalletsService(ISender sender, IWalletRepository wallets, ILogger<WalletsService> logger) : IWalletsService
{
    public async Task<Guid> CreateWalletAsync(Guid customerId, CancellationToken ct)
    {
        try
        {
            return await sender.Send(new CreateWalletCommand(customerId), ct);
        }
        catch (Exception ex) when (LogAndContinue(ex, "Failed to create wallet for customer {CustomerId}", customerId))
        {
            throw;
        }
    }

    public async Task<(WalletSnapshot Wallet, DateTimeOffset AsOf)> GetBalanceAsync(Guid walletId, Guid callerCustomerId, CancellationToken ct)
    {
        try
        {
            var result = await sender.Send(new GetBalanceQuery(walletId), ct);
            Ownership.EnsureOwns(callerCustomerId, result.Wallet.CustomerId);
            return (result.Wallet, result.AsOf);
        }
        catch (Exception ex) when (LogAndContinue(ex, "Failed to read balance for wallet {WalletId}", walletId))
        {
            throw;
        }
    }

    public async Task<TransferOutcome> CreditAsync(
        Guid walletId, Guid callerCustomerId, string rawBody, string amountNaira, string? reference,
        string idempotencyKey, string correlationId, CancellationToken ct)
    {
        try
        {
            var wallet = await wallets.GetByIdAsync(walletId, ct) ?? throw new NotFoundDomainException($"Wallet {walletId} was not found.");
            Ownership.EnsureOwns(callerCustomerId, wallet.CustomerId);

            var amount = AmountParser.ParseNaira(amountNaira);
            var payloadHash = PayloadHasher.ComputeHashHex(rawBody);

            return await sender.Send(new CreditWalletCommand(walletId, amount, reference, idempotencyKey, payloadHash, correlationId), ct);
        }
        catch (Exception ex) when (LogAndContinue(ex, "Failed to credit wallet {WalletId}", walletId))
        {
            throw;
        }
    }

    public async Task<StatementPage> GetStatementAsync(Guid walletId, Guid callerCustomerId, string? cursor, int pageSize, CancellationToken ct)
    {
        try
        {
            var wallet = await wallets.GetByIdAsync(walletId, ct) ?? throw new NotFoundDomainException($"Wallet {walletId} was not found.");
            Ownership.EnsureOwns(callerCustomerId, wallet.CustomerId);

            return await sender.Send(new GetStatementQuery(walletId, cursor, pageSize), ct);
        }
        catch (Exception ex) when (LogAndContinue(ex, "Failed to read statement for wallet {WalletId}", walletId))
        {
            throw;
        }
    }

    /// <summary>
    /// Logs only genuinely unexpected failures as errors; DomainException is an expected business rejection
    /// that the global exception handler already logs and maps to the right Problem Details response.
    /// Always returns false so the exception keeps propagating - this never swallows an error.
    /// </summary>
    private bool LogAndContinue(Exception ex, string message, object arg)
    {
        if (ex is not DomainException)
            logger.LogError(ex, message, arg);
        return false;
    }
}
