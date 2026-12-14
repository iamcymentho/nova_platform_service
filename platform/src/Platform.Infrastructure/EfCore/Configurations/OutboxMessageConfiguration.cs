using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Domain.Outbox;

namespace Platform.Infrastructure.EfCore.Configurations;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> b)
    {
        b.ToTable("outbox_messages");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedOnAdd().UseIdentityAlwaysColumn();
        b.Property(x => x.PayloadJson).HasColumnType("jsonb");
        b.Property(x => x.SchemaVersion).HasDefaultValue((short)1);
        b.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        b.Property(x => x.Attempts).HasDefaultValue(0);
        b.HasIndex(x => x.PublishedAt).HasFilter("published_at is null");
    }
}
