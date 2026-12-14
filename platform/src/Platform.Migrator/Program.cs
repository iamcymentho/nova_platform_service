using Microsoft.EntityFrameworkCore;
using Npgsql;
using Platform.Infrastructure.EfCore;

var connectionString = Environment.GetEnvironmentVariable("LEDGER_CONNECTION_STRING")
    ?? throw new InvalidOperationException("LEDGER_CONNECTION_STRING is required (should use the ledger_migrator role).");

Console.WriteLine("Applying EF Core migrations...");

var options = new DbContextOptionsBuilder<LedgerDbContext>()
    .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", LedgerDbContext.Schema))
    .UseSnakeCaseNamingConvention()
    .Options;

await using (var db = new LedgerDbContext(options))
{
    await db.Database.MigrateAsync();
}

Console.WriteLine("Migrations applied. Applying grants (infra/postgres/grants.sql)...");

var grantsPath = Environment.GetEnvironmentVariable("GRANTS_SQL_PATH") ?? "/app/grants.sql";
if (File.Exists(grantsPath))
{
    var grantsSql = await File.ReadAllTextAsync(grantsPath);
    await using var connection = new NpgsqlConnection(connectionString);
    await connection.OpenAsync();
    await using var cmd = connection.CreateCommand();
    cmd.CommandText = grantsSql;
    await cmd.ExecuteNonQueryAsync();
    Console.WriteLine("Grants applied.");
}
else
{
    Console.WriteLine($"Grants file not found at {grantsPath}, skipping.");
}

Console.WriteLine("Migrator finished successfully.");
