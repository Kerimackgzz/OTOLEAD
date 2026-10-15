using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Domain.Leads;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeadDiscovery.Infrastructure.Persistence.Configurations;

public sealed class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> builder)
    {
        builder.ToTable("Leads");
        builder.HasKey(lead => lead.Id);
        builder.HasAlternateKey(lead => new { lead.Id, lead.OwnerUserId });
        // SourceKey deduplicates per tenant; it is persistence-only and never published (v1 section 8.1).
        builder.HasIndex(lead => new { lead.OwnerUserId, lead.SourceKey }).IsUnique();
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(lead => lead.OwnerUserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(lead => lead.SourceType).HasMaxLength(20).IsRequired();
        builder.Property(lead => lead.SourceExternalId).HasMaxLength(500).IsRequired();
        builder.Property(lead => lead.SourceKey).HasMaxLength(550).IsRequired();
        builder.Property(lead => lead.SourceUrl).HasMaxLength(2048);
        builder.Property(lead => lead.DisplayName).HasMaxLength(300).IsRequired();
        builder.Property(lead => lead.CompanyName).HasMaxLength(300);
        builder.Property(lead => lead.JobTitle).HasMaxLength(300);
        builder.Property(lead => lead.Location).HasMaxLength(300);
        builder.Property(lead => lead.Industry).HasMaxLength(300);
        builder.Property(lead => lead.CompanySizeBand).HasMaxLength(50);
    }
}

public sealed class LeadSignalConfiguration : IEntityTypeConfiguration<LeadSignal>
{
    public void Configure(EntityTypeBuilder<LeadSignal> builder)
    {
        builder.ToTable("LeadSignals");
        builder.HasKey(signal => signal.Id);
        builder.HasIndex(signal => signal.LeadId);
        builder.HasOne(signal => signal.Lead)
            .WithMany(lead => lead.Signals)
            .HasForeignKey(signal => signal.LeadId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(signal => signal.Kind).HasMaxLength(20).IsRequired();
        builder.Property(signal => signal.Text).HasMaxLength(2000).IsRequired();
        builder.Property(signal => signal.SourceUrl).HasMaxLength(2048);
    }
}

public sealed class CampaignLeadConfiguration : IEntityTypeConfiguration<CampaignLead>
{
    public void Configure(EntityTypeBuilder<CampaignLead> builder)
    {
        builder.ToTable("CampaignLeads");
        builder.HasKey(item => new { item.CampaignId, item.LeadId });
        builder.HasAlternateKey(item => new { item.CampaignId, item.LeadId, item.OwnerUserId });
        builder.HasIndex(item => new { item.OwnerUserId, item.CampaignId });
        builder.HasOne<Campaign>()
            .WithMany()
            .HasForeignKey(item => new { item.CampaignId, item.OwnerUserId })
            .HasPrincipalKey(campaign => new { campaign.Id, campaign.OwnerUserId })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(item => item.Lead)
            .WithMany(lead => lead.Campaigns)
            .HasForeignKey(item => new { item.LeadId, item.OwnerUserId })
            .HasPrincipalKey(lead => new { lead.Id, lead.OwnerUserId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(item => item.PrefilterDecision).HasMaxLength(20).IsRequired();
        builder.Property(item => item.ReviewReason).HasMaxLength(500);
    }
}

public sealed class LeadAnalysisConfiguration : IEntityTypeConfiguration<LeadAnalysis>
{
    public void Configure(EntityTypeBuilder<LeadAnalysis> builder)
    {
        builder.ToTable("LeadAnalyses", table =>
        {
            table.HasCheckConstraint(
                "CK_LeadAnalyses_TotalScore",
                "\"TotalScore\" IS NULL OR (\"TotalScore\" >= 0 AND \"TotalScore\" <= 100)");
            table.HasCheckConstraint(
                "CK_LeadAnalyses_Confidence",
                "\"Confidence\" >= 0 AND \"Confidence\" <= 100");
            table.HasCheckConstraint(
                "CK_LeadAnalyses_CategoryRequiresScore",
                "(\"TotalScore\" IS NULL) = (\"Category\" IS NULL)");
        });
        builder.HasKey(analysis => analysis.Id);
        builder.HasIndex(analysis => new { analysis.CampaignId, analysis.LeadId }).IsUnique();
        builder.HasIndex(analysis => new { analysis.CampaignId, analysis.TotalScore });
        builder.HasOne(analysis => analysis.CampaignLead)
            .WithOne(item => item.Analysis)
            .HasForeignKey<LeadAnalysis>(analysis => new
            {
                analysis.CampaignId,
                analysis.LeadId,
                analysis.OwnerUserId
            })
            .HasPrincipalKey<CampaignLead>(item => new { item.CampaignId, item.LeadId, item.OwnerUserId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(analysis => analysis.MetricsJson).HasColumnType("jsonb");
        builder.Property(analysis => analysis.NeedSignalsJson).HasColumnType("jsonb");
        builder.Property(analysis => analysis.EvidenceJson).HasColumnType("jsonb");
        builder.Property(analysis => analysis.UncertaintiesJson).HasColumnType("jsonb");
        builder.Property(analysis => analysis.WhyFitJson).HasColumnType("jsonb");
        builder.Property(analysis => analysis.WhyNotHigherJson).HasColumnType("jsonb");
        builder.Property(analysis => analysis.MissingDataJson).HasColumnType("jsonb");
        builder.Property(analysis => analysis.BreakdownJson).HasColumnType("jsonb");
        builder.Property(analysis => analysis.Summary).HasMaxLength(4000).IsRequired();
        builder.Property(analysis => analysis.Provider).HasMaxLength(100).IsRequired();
        builder.Property(analysis => analysis.Model).HasMaxLength(100).IsRequired();
        builder.Property(analysis => analysis.PromptVersion).HasMaxLength(100).IsRequired();
        builder.Property(analysis => analysis.Category).HasMaxLength(20);
        builder.Property(analysis => analysis.WeightVersion).HasMaxLength(50).IsRequired();
    }
}
