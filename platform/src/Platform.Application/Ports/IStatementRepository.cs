using Platform.Domain.Transfers;

namespace Platform.Application.Ports;

public sealed record StatementPage(IReadOnlyList<JournalEntryView> Entries, string? NextCursor, DateTimeOffset AsOf);

/// <summary>Keyset-paginated statement reads (section 10.2: no OFFSET).</summary>
public interface IStatementRepository
{
    Task<StatementPage> GetPageAsync(Guid walletId, string? cursor, int pageSize, CancellationToken ct);
}
