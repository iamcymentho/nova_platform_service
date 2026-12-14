using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Platform.Infrastructure.EfCore;

/// <summary>Design-time factory so `dotnet ef migrations add` works without running the full Api host.</summary>
public sealed class LedgerDbContextFactory : IDesignTimeDbContextFactory<LedgerDbContext>
{
    public LedgerDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("LEDGER_CONNECTION_STRING")
            ?? "Host=localhost;Port=5432;Database=novapay;Username=ledger_app;Password=dev_password_change_me";

        var optionsBuilder = new DbContextOptionsBuilder<LedgerDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention();

        return new LedgerDbContext(optionsBuilder.Options);
    }
}
