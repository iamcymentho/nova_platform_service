using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Domain.Customers;
using Platform.Domain.Wallets;

namespace Platform.Infrastructure.EfCore.Configurations;

public sealed class WalletConfiguration : IEntityTypeConfiguration<Wallet>
{
    public void Configure(EntityTypeBuilder<Wallet> b)
    {
        b.ToTable("wallets", t =>
        {
            t.HasCheckConstraint("ck_wallets_currency", "currency = 'NGN'");
            t.HasCheckConstraint("ck_wallets_balance_non_negative", "balance_kobo >= 0");
            t.HasCheckConstraint("ck_wallets_status", "status in ('ACTIVE','FROZEN','CLOSED')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Currency).HasMaxLength(3).IsFixedLength();
        b.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId);
    }
}
