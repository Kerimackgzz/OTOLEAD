using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Domain.Icp;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeadDiscovery.Infrastructure.Persistence.Configurations;

public sealed class IcpProposalConfiguration : IEntityTypeConfiguration<IcpProposal>
{
    public void Configure(EntityTypeBuilder<IcpProposal> builder)
    {
        builder.ToTable("IcpProposals");
        builder.HasKey(proposal => proposal.Id);
        builder.HasAlternateKey(proposal => new { proposal.Id, proposal.OwnerUserId, proposal.CampaignId });
        builder.HasIndex(proposal => new { proposal.CampaignId, proposal.Revision }).IsUnique();
        builder.HasOne<Campaign>()
            .WithMany()
            .HasForeignKey(proposal => new { proposal.CampaignId, proposal.OwnerUserId })
            .HasPrincipalKey(campaign => new { campaign.Id, campaign.OwnerUserId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(proposal => proposal.ProposalVersion).HasMaxLength(64).IsRequired();
        builder.Property(proposal => proposal.Mode).HasMaxLength(10).IsRequired();
        builder.Property(proposal => proposal.ReasoningSummary).HasMaxLength(4000).IsRequired();
        builder.Property(proposal => proposal.Provider).HasMaxLength(100);
        builder.Property(proposal => proposal.Model).HasMaxLength(100);
        builder.Property(proposal => proposal.PromptVersion).HasMaxLength(100);
        builder.Property(proposal => proposal.Segments).HasColumnType("text[]");
        builder.Property(proposal => proposal.Countries).HasColumnType("text[]");
        builder.Property(proposal => proposal.Industries).HasColumnType("text[]");
        builder.Property(proposal => proposal.SubIndustries).HasColumnType("text[]");
        builder.Property(proposal => proposal.CompanySizes).HasColumnType("text[]");
        builder.Property(proposal => proposal.JobTitles).HasColumnType("text[]");
        builder.Property(proposal => proposal.Interests).HasColumnType("text[]");
        builder.Property(proposal => proposal.PositiveKeywords).HasColumnType("text[]");
        builder.Property(proposal => proposal.NegativeKeywords).HasColumnType("text[]");
        builder.Property(proposal => proposal.PlatformSuggestions).HasColumnType("text[]");
        builder.Property(proposal => proposal.NeedSignals).HasColumnType("text[]");
    }
}

public sealed class IcpApprovalConfiguration : IEntityTypeConfiguration<IcpApproval>
{
    public void Configure(EntityTypeBuilder<IcpApproval> builder)
    {
        builder.ToTable("IcpApprovals");
        builder.HasKey(approval => approval.Id);
        builder.HasIndex(approval => approval.ProposalId).IsUnique();
        builder.HasIndex(approval => new { approval.CampaignId, approval.Revision }).IsUnique();
        builder.HasOne(approval => approval.Proposal)
            .WithOne(proposal => proposal.Approval)
            .HasForeignKey<IcpApproval>(approval => new
            {
                approval.ProposalId,
                approval.OwnerUserId,
                approval.CampaignId
            })
            .HasPrincipalKey<IcpProposal>(proposal => new
            {
                proposal.Id,
                proposal.OwnerUserId,
                proposal.CampaignId
            })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(approval => approval.ProfileVersion).HasMaxLength(64).IsRequired();
        builder.Property(approval => approval.Segments).HasColumnType("text[]");
        builder.Property(approval => approval.Countries).HasColumnType("text[]");
        builder.Property(approval => approval.Industries).HasColumnType("text[]");
        builder.Property(approval => approval.SubIndustries).HasColumnType("text[]");
        builder.Property(approval => approval.CompanySizes).HasColumnType("text[]");
        builder.Property(approval => approval.JobTitles).HasColumnType("text[]");
        builder.Property(approval => approval.Interests).HasColumnType("text[]");
        builder.Property(approval => approval.PositiveKeywords).HasColumnType("text[]");
        builder.Property(approval => approval.NegativeKeywords).HasColumnType("text[]");
        builder.Property(approval => approval.PlatformSuggestions).HasColumnType("text[]");
        builder.Property(approval => approval.NeedSignals).HasColumnType("text[]");
    }
}
