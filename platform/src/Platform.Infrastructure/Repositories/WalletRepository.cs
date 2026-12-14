using Microsoft.EntityFrameworkCore;
using Npgsql;
using Platform.Application.Ports;
using Platform.Domain.Wallets;
using Platform.Infrastructure.EfCore;
using Platform.Shared.Errors;
using Platform.Shared.Money;

namespace Platform.Infrastructure.Repositories;

public sealed class WalletRepository(LedgerDbContext db) : IWalletRepository
{
    private const string PostgresForeignKeyViolation = "23503";

    public async Task<WalletSnapshot?> GetByIdAsync(Guid walletId, CancellationToken ct)
    {
        var wallet = await db.Wallets.AsNoTracking().FirstOrDefaultAsync(w => w.Id == walletId, ct);
        return wallet is null ? null : ToSnapshot(wallet);
    }

    public async Task<Guid> CreateAsync(Guid customerId, CancellationToken ct)
    {
        var wallet = new Wallet
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            Currency = "NGN",
            BalanceKobo = 0,
            Status = "ACTIVE",
            Version = 0,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Wallets.Add(wallet);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresForeignKeyViolation })
        {
            throw new NotFoundDomainException($"Customer {customerId} not found.");
        }
        return wallet.Id;
    }

    private static WalletSnapshot ToSnapshot(Wallet w) => new(
        w.Id, w.CustomerId, w.Currency, Kobo.FromKobo(w.BalanceKobo),
        Enum.Parse<WalletStatus>(w.Status[0] + w.Status[1..].ToLowerInvariant()), w.Version);
}
