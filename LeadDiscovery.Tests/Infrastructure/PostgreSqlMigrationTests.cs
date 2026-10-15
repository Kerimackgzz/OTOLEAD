using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Domain.Icp;
using LeadDiscovery.Domain.Leads;
using LeadDiscovery.Domain.Products;
using LeadDiscovery.Domain.Research;
using LeadDiscovery.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LeadDiscovery.Tests.Infrastructure;

public sealed class PostgreSqlMigrationTests
{
    [Fact]
    public async Task ProductCampaignMigrationAppliesToCiPostgreSql()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            return;

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        await using var dbContext = new AppDbContext(options);

        await dbContext.Database.MigrateAsync(CancellationToken.None);
        var appliedMigrations = await dbContext.Database.GetAppliedMigrationsAsync(
            CancellationToken.None);

        Assert.Contains(appliedMigrations, migration => migration.EndsWith("_ProductCampaign", StringComparison.Ordinal));
        _ = await dbContext.Products.CountAsync(CancellationToken.None);
        _ = await dbContext.Campaigns.CountAsync(CancellationToken.None);

        var ownerId = Guid.NewGuid();
        var otherOwnerId = Guid.NewGuid();
        dbContext.Users.AddRange(
            new ApplicationUser { Id = ownerId, UserName = $"owner-{ownerId:N}" },
            new ApplicationUser { Id = otherOwnerId, UserName = $"owner-{otherOwnerId:N}" });
        var now = DateTimeOffset.UtcNow;
        var product = new Product
        {
            Id = Guid.NewGuid(),
            OwnerUserId = ownerId,
            Name = "Tenant-owned product",
            Description = "PostgreSQL constraint fixture",
            SalesModel = SalesModel.B2B,
            CreatedAt = now,
            UpdatedAt = now
        };
        dbContext.Products.Add(product);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        dbContext.Campaigns.Add(new Campaign
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            OwnerUserId = otherOwnerId,
            Name = "Cross-tenant attempt",
            Status = CampaignStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        });

        await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task LeadScoringMigrationEnforcesTenantAndIntegrityConstraintsOnCiPostgreSql()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            return;

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
        await using (var migrator = new AppDbContext(options))
        {
            await migrator.Database.MigrateAsync(CancellationToken.None);
            var applied = await migrator.Database.GetAppliedMigrationsAsync(CancellationToken.None);
            Assert.Contains(applied, migration => migration.EndsWith("_LeadScoringIcp", StringComparison.Ordinal));
        }

        var ownerId = Guid.NewGuid();
        var otherOwnerId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var productId = Guid.NewGuid();
        var campaignId = Guid.NewGuid();
        await using (var seed = new AppDbContext(options))
        {
            seed.Users.AddRange(
                new ApplicationUser { Id = ownerId, UserName = $"owner-{ownerId:N}" },
                new ApplicationUser { Id = otherOwnerId, UserName = $"owner-{otherOwnerId:N}" });
            seed.Products.Add(new Product
            {
                Id = productId,
                OwnerUserId = ownerId,
                Name = "Tenant-owned product",
                Description = "Back-03 constraint fixture",
                SalesModel = SalesModel.B2B,
                CreatedAt = now,
                UpdatedAt = now
            });
            seed.Campaigns.Add(new Campaign
            {
                Id = campaignId,
                ProductId = productId,
                OwnerUserId = ownerId,
                Name = "Campaign",
                Status = CampaignStatus.Draft,
                CreatedAt = now,
                UpdatedAt = now
            });
            await seed.SaveChangesAsync(CancellationToken.None);
        }

        var proposalId = Guid.NewGuid();
        await using (var valid = new AppDbContext(options))
        {
            valid.IcpProposals.Add(Proposal(proposalId, ownerId, campaignId, 1, now));
            await valid.SaveChangesAsync(CancellationToken.None);
        }

        // Cross-tenant ICP proposal, research job and campaign lead are rejected by composite foreign keys.
        await using (var crossProposal = new AppDbContext(options))
        {
            crossProposal.IcpProposals.Add(Proposal(Guid.NewGuid(), otherOwnerId, campaignId, 2, now));
            await Assert.ThrowsAsync<DbUpdateException>(() => crossProposal.SaveChangesAsync(CancellationToken.None));
        }

        await using (var crossJob = new AppDbContext(options))
        {
            crossJob.ResearchJobs.Add(new ResearchJob
            {
                Id = Guid.NewGuid(),
                OwnerUserId = otherOwnerId,
                CampaignId = campaignId,
                Sources = ["Mock"],
                Status = "Queued",
                IsMock = true,
                CreatedAt = now
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => crossJob.SaveChangesAsync(CancellationToken.None));
        }

        var leadId = Guid.NewGuid();
        await using (var leadSeed = new AppDbContext(options))
        {
            leadSeed.Leads.Add(NewLead(leadId, otherOwnerId, "Mock:cross", now));
            await leadSeed.SaveChangesAsync(CancellationToken.None);
        }

        await using (var crossLead = new AppDbContext(options))
        {
            crossLead.CampaignLeads.Add(new CampaignLead
            {
                OwnerUserId = ownerId,
                CampaignId = campaignId,
                LeadId = leadId,
                PrefilterDecision = "Included",
                CreatedAt = now
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => crossLead.SaveChangesAsync(CancellationToken.None));
        }

        // The same source identity is unique per tenant but may exist for a different tenant.
        await using (var duplicateKey = new AppDbContext(options))
        {
            duplicateKey.Leads.Add(NewLead(Guid.NewGuid(), otherOwnerId, "Mock:cross", now));
            await Assert.ThrowsAsync<PersistenceConflictException>(
                () => duplicateKey.SaveChangesAsync(CancellationToken.None));
        }

        await using (var sameKeyOtherTenant = new AppDbContext(options))
        {
            sameKeyOtherTenant.Leads.Add(NewLead(Guid.NewGuid(), ownerId, "Mock:cross", now));
            await sameKeyOtherTenant.SaveChangesAsync(CancellationToken.None);
        }

        // One approval per proposal; revisions are unique per campaign.
        await using (var approvals = new AppDbContext(options))
        {
            approvals.IcpApprovals.Add(Approval(proposalId, ownerId, campaignId, 2, now));
            await approvals.SaveChangesAsync(CancellationToken.None);
        }

        await using (var secondApproval = new AppDbContext(options))
        {
            secondApproval.IcpApprovals.Add(Approval(proposalId, ownerId, campaignId, 3, now));
            await Assert.ThrowsAsync<PersistenceConflictException>(
                () => secondApproval.SaveChangesAsync(CancellationToken.None));
        }

        await using (var duplicateRevision = new AppDbContext(options))
        {
            duplicateRevision.IcpProposals.Add(Proposal(Guid.NewGuid(), ownerId, campaignId, 1, now));
            await Assert.ThrowsAsync<PersistenceConflictException>(
                () => duplicateRevision.SaveChangesAsync(CancellationToken.None));
        }

        // Score integrity is also enforced by the database.
        var ownLeadId = Guid.NewGuid();
        await using (var scored = new AppDbContext(options))
        {
            scored.Leads.Add(NewLead(ownLeadId, ownerId, "Mock:scored", now));
            scored.CampaignLeads.Add(new CampaignLead
            {
                OwnerUserId = ownerId,
                CampaignId = campaignId,
                LeadId = ownLeadId,
                PrefilterDecision = "Included",
                CreatedAt = now
            });
            await scored.SaveChangesAsync(CancellationToken.None);
        }

        await using (var outOfRange = new AppDbContext(options))
        {
            outOfRange.LeadAnalyses.Add(Analysis(ownerId, campaignId, ownLeadId, 101, "Hot", now));
            await Assert.ThrowsAsync<DbUpdateException>(() => outOfRange.SaveChangesAsync(CancellationToken.None));
        }

        await using (var categoryWithoutScore = new AppDbContext(options))
        {
            categoryWithoutScore.LeadAnalyses.Add(Analysis(ownerId, campaignId, ownLeadId, null, "Hot", now));
            await Assert.ThrowsAsync<DbUpdateException>(
                () => categoryWithoutScore.SaveChangesAsync(CancellationToken.None));
        }

        await using (var unscored = new AppDbContext(options))
        {
            unscored.LeadAnalyses.Add(Analysis(ownerId, campaignId, ownLeadId, null, null, now));
            await unscored.SaveChangesAsync(CancellationToken.None);
        }
    }

    private static IcpProposal Proposal(Guid id, Guid ownerId, Guid campaignId, int revision, DateTimeOffset now) => new()
    {
        Id = id,
        OwnerUserId = ownerId,
        CampaignId = campaignId,
        ProposalVersion = $"pv_{id:N}",
        Revision = revision,
        Mode = "Manual",
        ReasoningSummary = "Manual ICP proposal.",
        CreatedAt = now
    };

    private static IcpApproval Approval(Guid proposalId, Guid ownerId, Guid campaignId, int revision, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        OwnerUserId = ownerId,
        CampaignId = campaignId,
        ProposalId = proposalId,
        ProfileVersion = $"iv_{Guid.NewGuid():N}",
        Revision = revision,
        ApprovedAt = now
    };

    private static Lead NewLead(Guid id, Guid ownerId, string sourceKey, DateTimeOffset now) => new()
    {
        Id = id,
        OwnerUserId = ownerId,
        SourceType = "Mock",
        SourceExternalId = sourceKey,
        SourceKey = sourceKey,
        DisplayName = "Example Finance Ltd",
        CollectedAt = now,
        IsMock = true
    };

    private static LeadAnalysis Analysis(
        Guid ownerId,
        Guid campaignId,
        Guid leadId,
        int? totalScore,
        string? category,
        DateTimeOffset now) => new()
        {
            Id = Guid.NewGuid(),
            OwnerUserId = ownerId,
            CampaignId = campaignId,
            LeadId = leadId,
            Summary = "Mock analysis.",
            Provider = "deterministic-mock",
            Model = "mock-analysis-v1",
            PromptVersion = "lead-analysis-v1",
            AnalysedAt = now,
            IsMock = true,
            TotalScore = totalScore,
            Category = category,
            Confidence = 0,
            WeightVersion = "b2b-v1"
        };
}
