using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Platform.Application.Ports;
using Platform.Infrastructure;
using Platform.Infrastructure.EfCore;
using Testcontainers.PostgreSql;

namespace Platform.IntegrationTests;

/// <summary>
/// One real Postgres container for the whole test run (section 16: "Tests use real PostgreSQL. No
/// in-memory database for the money path."). Migrations run once; each test creates its own
/// customers/wallets with fresh GUIDs so tests never collide with each other's data.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer _container = null!;
    private ServiceProvider _services = null!;

    public string ConnectionString { get; private set; } = null!;
    public IWalletRepository WalletRepository => _services.GetRequiredService<IWalletRepository>();
    public ITransferExecutor TransferExecutor => _services.GetRequiredService<ITransferExecutor>();
    public IStatementRepository StatementRepository => _services.GetRequiredService<IStatementRepository>();

    public async Task InitializeAsync()
    {
        _container = new PostgreSqlBuilder("postgres:16")
            .WithDatabase("novapay")
            .WithUsername("postgres")
            .WithPassword("postgres")
            .Build();
        await _container.StartAsync();

        // Fifty parallel transfers against one wallet serialize on that wallet's row lock; on a slow CI
        // runner that queue alone can exceed Npgsql's 30s default command timeout, which is a test
        // environment limit, not evidence of a real deadlock - so give it headroom here.
        var connectionStringBuilder = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            CommandTimeout = 120
        };
        ConnectionString = connectionStringBuilder.ConnectionString;

        var services = new ServiceCollection();
        services.AddPlatformInfrastructure(ConnectionString);
        _services = services.BuildServiceProvider();

        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await _container.DisposeAsync();
    }

    /// <summary>Inserts a customer row directly - wallet creation has an FK to customers, and customer
    /// onboarding is out of scope for this phase (see docs/ASSUMPTIONS.md).</summary>
    public async Task<Guid> CreateCustomerAsync()
    {
        var id = Guid.NewGuid();
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "insert into ledger.customers (id, kyc_tier, status, created_at) values (@id, 1, 'ACTIVE', now())";
        cmd.Parameters.AddWithValue("id", id);
        await cmd.ExecuteNonQueryAsync();
        return id;
    }

    public async Task<Guid> CreateWalletAsync(long initialBalanceKobo = 0)
    {
        var customerId = await CreateCustomerAsync();
        var walletId = await WalletRepository.CreateAsync(customerId, CancellationToken.None);
        if (initialBalanceKobo > 0)
        {
            await using var connection = new NpgsqlConnection(ConnectionString);
            await connection.OpenAsync();
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "update ledger.wallets set balance_kobo = @balance where id = @id";
            cmd.Parameters.AddWithValue("balance", initialBalanceKobo);
            cmd.Parameters.AddWithValue("id", walletId);
            await cmd.ExecuteNonQueryAsync();
        }
        return walletId;
    }

    public async Task<T> ExecuteScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        var result = (await cmd.ExecuteScalarAsync())!;
        return (T)Convert.ChangeType(result, typeof(T));
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}
