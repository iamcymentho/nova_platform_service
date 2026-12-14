using Platform.Domain.Transfers;
using Platform.Shared.Money;

namespace Platform.Application.Ports;

public sealed record TransferExecutionRequest(
    Guid SourceWalletId,
    Guid DestinationWalletId,
    Kobo Amount,
    string IdempotencyKey,
    string PayloadHashHex,
    string? Reference,
    string CorrelationId,
    string Actor);

/// <summary>
/// The single-method port for the locked transfer transaction (section 6.3). Implemented in
/// Platform.Persistence with raw Npgsql SQL and SELECT ... FOR UPDATE. This is the only place
/// allowed to take wallet row locks; nothing in Platform.Ledger touches EF Core or Npgsql directly.
/// Throws the relevant DomainException (Platform.Shared.Errors) for every rejection and idempotency
/// case in section 6.2's table; only returns normally for a POSTED transfer (fresh 201) or a replay
/// of a POSTED transfer (200, IsIdempotentReplay = true).
/// </summary>
public interface ITransferExecutor
{
    Task<TransferOutcome> ExecuteAsync(TransferExecutionRequest request, CancellationToken ct);
}
