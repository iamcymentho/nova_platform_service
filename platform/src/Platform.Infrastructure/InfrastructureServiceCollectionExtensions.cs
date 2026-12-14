using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Platform.Application.Ports;
using Platform.Infrastructure.EfCore;
using Platform.Infrastructure.RawSql;
using Platform.Infrastructure.Repositories;
using Platform.Shared.Time;

namespace Platform.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddPlatformInfrastructure(this IServiceCollection services, string connectionString)
    {
        var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
        var dataSource = dataSourceBuilder.Build();
        services.AddSingleton(dataSource);

        services.AddDbContext<LedgerDbContext>(options =>
            options.UseNpgsql(dataSource, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", LedgerDbContext.Schema))
                .UseSnakeCaseNamingConvention());

        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IWalletRepository, WalletRepository>();
        services.AddScoped<IStatementRepository, StatementRepository>();
        services.AddSingleton<ITransferExecutor, TransferExecutor>();

        return services;
    }
}
