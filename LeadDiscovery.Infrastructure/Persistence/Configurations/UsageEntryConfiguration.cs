using LeadDiscovery.Domain.Research;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeadDiscovery.Infrastructure.Persistence.Configurations;

public sealed class UsageEntryConfiguration : IEntityTypeConfiguration<UsageEntry>
{
    public void Configure(EntityTypeBuilder<UsageEntry> builder)
    {
        builder.ToTable("UsageEntries");
        builder.HasKey(entry => entry.Id);
        builder.HasIndex(entry => new { entry.OwnerUserId, entry.CreatedAt });
        builder.HasIndex(entry => entry.JobId);
        builder.HasIndex(entry => entry.CampaignId);

        builder.Property(entry => entry.Kind).HasMaxLength(10).IsRequired();
        builder.Property(entry => entry.Operation).HasMaxLength(80).IsRequired();
        builder.Property(entry => entry.Provider).HasMaxLength(40).IsRequired();
        builder.Property(entry => entry.Model).HasMaxLength(80);
        builder.Property(entry => entry.CostUsd).HasPrecision(18, 8);
    }
}
