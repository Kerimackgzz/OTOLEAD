using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Icp;
using LeadDiscovery.Application.Leads;
using LeadDiscovery.Application.Research;
using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Domain.Products;
using LeadDiscovery.Infrastructure.Persistence;
using LeadDiscovery.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using static LeadDiscovery.Tests.Backend.BackendTestSupport;

namespace LeadDiscovery.Tests.Infrastructure;

/// <summary>
/// INTEG-01 flows against real PostgreSQL (text[] arrays, jsonb, composite tenant keys, optimistic job claims).
/// Like the other PostgreSQL tests this returns early without <c>ConnectionStrings__DefaultConnection</c>; the CI
/// <c>Validate</c> run provides the service. It is one test on purpose: the job queue is shared database state, so
/// only one test may have <c>Queued</c> jobs at a time.
/// </summary>
[Collection(LeadDiscovery.Tests.Web.PostgreSqlJobsGroup.Name)]
public sealed class PostgreSqlIntegrationTests
{
    [Fact]
    public async Task MockIcpResearchJobAndLeadsRunEndToEndOnCiPostgreSql()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            return;

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
        await using (var migrator = new AppDbContext(options))
            await migrator.Database.MigrateAsync(CancellationToken.None);

        var owner = Guid.NewGuid();
        var stranger = Guid.NewGuid();
        var campaignId = await SeedAsync(options, owner, stranger);

        // 1) Mock AI proposal: provenance and text[] arrays round-trip, then the user approves an edited profile.
        ApprovedIcpResponse approved;
        await using (var icpDb = new AppDbContext(options))
        {
            var service = IcpFor(icpDb, owner);
            var proposal = await service.ProposeAsync(
                campaignId,
                new IcpProposeRequest(IcpProposalMode.Ai, null),
                CancellationToken.None);
            Assert.True(proposal.IsMock);
            Assert.Equal("mock", proposal.Provider);
            approved = await service.ApproveAsync(
                campaignId,
                new IcpApproveRequest(
                    proposal.ProposalId,
                    proposal.ProposalVersion,
                    Profile(industries: []) with { PositiveKeywords = ["virtual card"], Countries = ["GB"] }),
                CancellationToken.None);
        }

        await using (var readDb = new AppDbContext(options))
        {
            var current = await IcpFor(readDb, owner).GetCurrentAsync(campaignId, CancellationToken.None);
            Assert.Equal("Approved", current.Status);
            Assert.Equal(approved.ProfileVersion, current.ProfileVersion);
            Assert.Equal(["virtual card"], current.Profile.PositiveKeywords);
            Assert.Equal(["GB"], current.Profile.Countries);
            await Assert.ThrowsAsync<LeadDiscovery.Application.Common.Exceptions.ResourceNotFoundException>(
                () => IcpFor(readDb, stranger).GetCurrentAsync(campaignId, CancellationToken.None));
        }

        // 2) A job over a working and a blocked source: claimed, run as the owner, completed from a fresh context.
        Guid jobId;
        await using (var startDb = new AppDbContext(options))
        {
            var job = await JobsFor(startDb, owner).StartAsync(
                campaignId,
                new ResearchJobStartRequest([SourceType.Mock, SourceType.LinkedIn]),
                CancellationToken.None);
            jobId = job.Id;
            Assert.Equal(ResearchJobStatus.Queued, job.Status);
        }

        ResearchJobExecution execution;
        ResearchJobResult result;
        await using (var claimDb = new AppDbContext(options))
        {
            execution = (await new ResearchJobDispatcher(claimDb)
                .ClaimNextAsync(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(10), CancellationToken.None))!;
            Assert.NotNull(execution);
            Assert.Equal(jobId, execution.JobId);
        }

        await using (var runDb = new AppDbContext(options))
        {
            result = await RunnerFor(runDb, owner, analyzer: new ScoringAnalyzer()).RunAsync(execution, CancellationToken.None);
        }

        await using (var finishDb = new AppDbContext(options))
        {
            await new ResearchJobDispatcher(finishDb)
                .CompleteAsync(execution, result, DateTimeOffset.UtcNow, CancellationToken.None);
        }

        Assert.Equal(ResearchJobStatus.Blocked, result.Status);
        Assert.Equal(ResearchJobErrorCode.PermissionDenied, result.ErrorCode);
        Assert.True(result.LeadCount > 0);

        await using (var verifyDb = new AppDbContext(options))
        {
            var state = await JobsFor(verifyDb, owner).GetAsync(campaignId, jobId, CancellationToken.None);
            Assert.Equal(ResearchJobStatus.Blocked, state.Status);
            Assert.Equal(ResearchJobErrorCode.PermissionDenied, state.Error!.Code);
            Assert.True(state.IsMock);

            var page = await LeadsFor(verifyDb, owner).ListAsync(
                campaignId,
                new CampaignLeadFilter(null, null, [], [], [], [], null, null, "score_desc", 1, 100),
                CancellationToken.None);
            Assert.Equal(result.LeadCount, page.TotalCount);
            Assert.All(page.Items, item =>
            {
                Assert.True(item.Candidate.IsMock);
                Assert.Equal(80, item.Score!.TotalScore);
                Assert.Equal(LeadCategory.Warm, item.Score.Category);
            });

            // jsonb metrics/evidence and the Backend score survive a round trip through PostgreSQL.
            var detail = await LeadsFor(verifyDb, owner).GetAsync(campaignId, page.Items[0].LeadId, CancellationToken.None);
            Assert.True(detail.Analysis!.IsMock);
            Assert.Equal("ev-1", Assert.Single(detail.Analysis.Evidence).Id);
            Assert.Contains(
                detail.Analysis.Metrics,
                metric => metric.Criterion == AnalysisCriterion.PurchaseIntent && metric.Value == 80);
            Assert.Equal("b2c-v1", detail.Score!.WeightVersion);

            // Tenant isolation: another user sees neither the job nor the leads.
            await Assert.ThrowsAsync<LeadDiscovery.Application.Common.Exceptions.ResourceNotFoundException>(
                () => JobsFor(verifyDb, stranger).GetAsync(campaignId, jobId, CancellationToken.None));
            await Assert.ThrowsAsync<LeadDiscovery.Application.Common.Exceptions.ResourceNotFoundException>(
                () => LeadsFor(verifyDb, stranger).GetAsync(campaignId, page.Items[0].LeadId, CancellationToken.None));
            Assert.Equal(page.Items.Count, await verifyDb.CampaignLeads.CountAsync(item => item.CampaignId == campaignId));
        }

        // 3) A second run of the same search is idempotent (per-tenant source keys).
        var leadsBefore = await CountLeadsAsync(options, owner);
        await RunJobToCompletionAsync(options, owner, campaignId, [SourceType.Mock]);
        Assert.Equal(leadsBefore, await CountLeadsAsync(options, owner));

        // 4) Two workers racing for one job: exactly one claim succeeds on PostgreSQL.
        await using (var seedDb = new AppDbContext(options))
        {
            await JobsFor(seedDb, owner).StartAsync(
                campaignId,
                new ResearchJobStartRequest([SourceType.Mock]),
                CancellationToken.None);
        }

        await using var first = new AppDbContext(options);
        await using var second = new AppDbContext(options);
        var now = DateTimeOffset.UtcNow;
        var claims = await Task.WhenAll(
            new ResearchJobDispatcher(first).ClaimNextAsync(now, TimeSpan.FromMinutes(10), CancellationToken.None),
            new ResearchJobDispatcher(second).ClaimNextAsync(now, TimeSpan.FromMinutes(10), CancellationToken.None));
        var winner = Assert.Single(claims, claim => claim is not null)!;

        await using (var finishWinner = new AppDbContext(options))
        {
            await new ResearchJobDispatcher(finishWinner).CompleteAsync(
                winner,
                new ResearchJobResult(ResearchJobStatus.Completed, 100, null, false, null, 0),
                DateTimeOffset.UtcNow,
                CancellationToken.None);
        }

        // 5) A Running job is reclaimed only after its lease expires (the worker that held it is gone).
        await using (var crashDb = new AppDbContext(options))
        {
            await JobsFor(crashDb, owner).StartAsync(
                campaignId,
                new ResearchJobStartRequest([SourceType.Mock]),
                CancellationToken.None);
        }

        await using var lease = new AppDbContext(options);
        var started = DateTimeOffset.UtcNow;
        var lost = await new ResearchJobDispatcher(lease).ClaimNextAsync(started, TimeSpan.FromMinutes(10), CancellationToken.None);
        Assert.NotNull(lost);
        await using var early = new AppDbContext(options);
        Assert.Null(await new ResearchJobDispatcher(early).ClaimNextAsync(
            started.AddMinutes(1), TimeSpan.FromMinutes(10), CancellationToken.None));
        await using var late = new AppDbContext(options);
        var reclaimed = await new ResearchJobDispatcher(late).ClaimNextAsync(
            started.AddMinutes(11), TimeSpan.FromMinutes(10), CancellationToken.None);
        Assert.Equal(lost.JobId, reclaimed!.JobId);
        await using var done = new AppDbContext(options);
        await new ResearchJobDispatcher(done).CompleteAsync(
            reclaimed,
            new ResearchJobResult(ResearchJobStatus.Completed, 100, null, false, null, 0),
            DateTimeOffset.UtcNow,
            CancellationToken.None);
    }

    private static async Task<Guid> SeedAsync(DbContextOptions<AppDbContext> options, Guid owner, Guid stranger)
    {
        var now = DateTimeOffset.UtcNow;
        var productId = Guid.NewGuid();
        var campaignId = Guid.NewGuid();
        await using var db = new AppDbContext(options);
        db.Users.AddRange(
            new ApplicationUser { Id = owner, UserName = $"owner-{owner:N}" },
            new ApplicationUser { Id = stranger, UserName = $"owner-{stranger:N}" });
        db.Products.Add(new Product
        {
            Id = productId,
            OwnerUserId = owner,
            Name = "Virtual cards",
            Description = "Travel-friendly virtual cards",
            SalesModel = SalesModel.B2C,
            CreatedAt = now,
            UpdatedAt = now
        });
        db.Campaigns.Add(new Campaign
        {
            Id = campaignId,
            ProductId = productId,
            OwnerUserId = owner,
            Name = "UK card users",
            Status = CampaignStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        });
        await db.SaveChangesAsync(CancellationToken.None);
        return campaignId;
    }

    private static async Task RunJobToCompletionAsync(
        DbContextOptions<AppDbContext> options,
        Guid owner,
        Guid campaignId,
        SourceType[] sources)
    {
        await using (var startDb = new AppDbContext(options))
        {
            await JobsFor(startDb, owner).StartAsync(
                campaignId,
                new ResearchJobStartRequest(sources),
                CancellationToken.None);
        }

        await using var db = new AppDbContext(options);
        var dispatcher = new ResearchJobDispatcher(db);
        var execution = await dispatcher.ClaimNextAsync(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(10), CancellationToken.None);
        Assert.NotNull(execution);
        await using var runDb = new AppDbContext(options);
        var result = await RunnerFor(runDb, owner, analyzer: new ScoringAnalyzer()).RunAsync(execution, CancellationToken.None);
        await using var finishDb = new AppDbContext(options);
        await new ResearchJobDispatcher(finishDb).CompleteAsync(execution, result, DateTimeOffset.UtcNow, CancellationToken.None);
        Assert.Equal(ResearchJobStatus.Completed, result.Status);
    }

    private static async Task<long> CountLeadsAsync(DbContextOptions<AppDbContext> options, Guid owner)
    {
        await using var db = new AppDbContext(options);
        return await db.Leads.LongCountAsync(lead => lead.OwnerUserId == owner);
    }

    private sealed class ScoringAnalyzer : ILeadAnalyzer
    {
        public Task<LeadAnalysisResult?> AnalyzeAsync(LeadAnalysisInput input, CancellationToken cancellationToken) =>
            Task.FromResult<LeadAnalysisResult?>(Analysis([Metric(AnalysisCriterion.PurchaseIntent, 80, "ev-1")]));
    }
}
