using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeadDiscovery.Infrastructure.Persistence.Configurations;

public sealed class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> builder)
    {
        builder.ToTable("Campaigns");
        builder.HasKey(campaign => campaign.Id);
        builder.HasAlternateKey(campaign => new { campaign.Id, campaign.OwnerUserId });
        builder.HasIndex(campaign => campaign.OwnerUserId);
        builder.HasIndex(campaign => new { campaign.OwnerUserId, campaign.ProductId });
        builder.HasOne(campaign => campaign.Product)
            .WithMany()
            .HasForeignKey(campaign => new { campaign.ProductId, campaign.OwnerUserId })
            .HasPrincipalKey(product => new { product.Id, product.OwnerUserId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(campaign => campaign.Name).HasMaxLength(200).IsRequired();
        builder.Property(campaign => campaign.Description).HasMaxLength(2000);
        builder.Property(campaign => campaign.Status).HasConversion<string>().HasMaxLength(20);
    }
}
