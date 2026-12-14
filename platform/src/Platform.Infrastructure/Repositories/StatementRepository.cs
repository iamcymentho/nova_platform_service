using System.Text;
using Npgsql;
using Platform.Domain.Transfers;
using Platform.Application.Ports;

namespace Platform.Infrastructure.Repositories;

/// <summary>Keyset pagination on (created_at desc, id desc) - no OFFSET (section 10.2).</summary>
public sealed class StatementRepository(NpgsqlDataSource dataSource) : IStatementRepository
{
    public async Task<StatementPage> GetPageAsync(Guid walletId, string? cursor, int pageSize, CancellationToken ct)
    {
        var (cursorCreatedAt, cursorId) = DecodeCursor(cursor);

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            select id, transfer_id, wallet_id, direction, amount_kobo, created_at
            from ledger.journal_entries
            where wallet_id = @walletId
              and (@cursorCreatedAt::timestamptz is null or (created_at, id) < (@cursorCreatedAt, @cursorId))
            order by created_at desc, id desc
            limit @limit
            """;
        cmd.Parameters.AddWithValue("walletId", walletId);
        cmd.Parameters.AddWithValue("cursorCreatedAt", (object?)cursorCreatedAt ?? DBNull.Value);
        cmd.Parameters.AddWithValue("cursorId", cursorId ?? 0L);
        cmd.Parameters.AddWithValue("limit", pageSize);

        var entries = new List<JournalEntryView>();
        await using (var reader = await cmd.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                entries.Add(new JournalEntryView(
                    reader.GetInt64(0),
                    reader.GetGuid(1),
                    reader.GetGuid(2),
                    reader.GetString(3) == "DR" ? JournalDirection.Debit : JournalDirection.Credit,
                    reader.GetInt64(4),
                    reader.GetFieldValue<DateTimeOffset>(5)));
            }
        }

        var nextCursor = entries.Count == pageSize
            ? EncodeCursor(entries[^1].CreatedAt, entries[^1].Id)
            : null;

        return new StatementPage(entries, nextCursor, DateTimeOffset.UtcNow);
    }

    private static (DateTimeOffset? createdAt, long? id) DecodeCursor(string? cursor)
    {
        if (string.IsNullOrEmpty(cursor)) return (null, null);
        var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(cursor));
        var parts = decoded.Split('|');
        return (DateTimeOffset.Parse(parts[0], null, System.Globalization.DateTimeStyles.RoundtripKind), long.Parse(parts[1]));
    }

    private static string EncodeCursor(DateTimeOffset createdAt, long id) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes($"{createdAt:O}|{id}"));
}
