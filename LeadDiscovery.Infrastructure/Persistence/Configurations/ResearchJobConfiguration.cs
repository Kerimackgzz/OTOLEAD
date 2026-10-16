using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Domain.Research;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeadDiscovery.Infrastructure.Persistence.Configurations;

public sealed class ResearchJobConfiguration : IEntityTypeConfiguration<ResearchJob>
{
    public void Configure(EntityTypeBuilder<ResearchJob> builder)
    {
        builder.ToTable("ResearchJobs", table => table.HasCheckConstraint(
            "CK_ResearchJobs_Progress",
            "\"Progress\" IS NULL OR (\"Progress\" >= 0 AND \"Progress\" <= 100)"));
        builder.HasKey(job => job.Id);
        builder.HasIndex(job => new { job.CampaignId, job.CreatedAt });
        builder.HasOne<Campaign>()
            .WithMany()
            .HasForeignKey(job => new { job.CampaignId, job.OwnerUserId })
            .HasPrincipalKey(campaign => new { campaign.Id, campaign.OwnerUserId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(job => job.Sources).HasColumnType("text[]");
        // Optimistic claim: a worker takes a job by compare-and-set on these two columns.
        builder.Property(job => job.Status).HasMaxLength(20).IsRequired().IsConcurrencyToken();
        builder.Property(job => job.StartedAt).IsConcurrencyToken();
        builder.Property(job => job.ErrorCode).HasMaxLength(40);
        builder.Property(job => job.ErrorMessage).HasMaxLength(500);
    }
}
