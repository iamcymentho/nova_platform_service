using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Domain.Transfers;
using Platform.Domain.Wallets;

namespace Platform.Infrastructure.EfCore.Configurations;

public sealed class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> b)
    {
        b.ToTable("journal_entries", t =>
        {
            t.HasCheckConstraint("ck_journal_direction", "direction in ('DR','CR')");
            t.HasCheckConstraint("ck_journal_amount_positive", "amount_kobo > 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedOnAdd().UseIdentityAlwaysColumn();
        b.Property(x => x.Direction).HasMaxLength(2).IsFixedLength();
        b.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        b.HasIndex(x => new { x.WalletId, x.CreatedAt, x.Id }).IsDescending(false, true, true);
        b.HasIndex(x => x.TransferId);
        b.HasOne<Transfer>().WithMany().HasForeignKey(x => x.TransferId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Wallet>().WithMany().HasForeignKey(x => x.WalletId).OnDelete(DeleteBehavior.Restrict);
    }
}
