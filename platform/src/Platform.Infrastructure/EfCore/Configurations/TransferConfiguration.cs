using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Domain.Transfers;
using Platform.Domain.Wallets;

namespace Platform.Infrastructure.EfCore.Configurations;

public sealed class TransferConfiguration : IEntityTypeConfiguration<Transfer>
{
    public void Configure(EntityTypeBuilder<Transfer> b)
    {
        b.ToTable("transfers", t =>
        {
            t.HasCheckConstraint("ck_transfers_amount_positive", "amount_kobo > 0");
            t.HasCheckConstraint("ck_transfers_status", "status in ('POSTED','REJECTED','REVERSED','PENDING')");
            t.HasCheckConstraint("ck_transfers_distinct_wallets", "source_wallet_id <> destination_wallet_id");
        });
        b.HasKey(x => x.Id);
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.SourceWalletId, x.CreatedAt });
        b.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        b.HasOne<Wallet>().WithMany().HasForeignKey(x => x.SourceWalletId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Wallet>().WithMany().HasForeignKey(x => x.DestinationWalletId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Transfer>().WithMany().HasForeignKey(x => x.ReversalOf).OnDelete(DeleteBehavior.Restrict);
    }
}
