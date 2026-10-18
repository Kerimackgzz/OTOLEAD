using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Research;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.Persistence;
using LeadDiscovery.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static LeadDiscovery.Tests.Backend.BackendTestSupport;

namespace LeadDiscovery.Tests.Backend;

/// <summary>INTEG-01: the research runner calls the (mock) lead-analysis port; the backend scores the raw metrics.</summary>
public sealed class LeadAnalysisIntegrationTests
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(10);

    private static ILeadAnalysisService MockAnalysisService() =>
        new ServiceCollection().AddMockLeadAnalysis().BuildServiceProvider().GetRequiredService<ILeadAnalysisService>();

    private static async Task<ResearchJobResult> RunJobAsync(
        AppDbContext db,
        Guid user,
        Guid campaignId,
        ILeadAnalyzer analyzer)
    {
        await JobsFor(db, user).StartAsync(campaignId, new ResearchJobStartRequest([SourceType.Mock]), CancellationToken.None);
        var dispatcher = new ResearchJobDispatcher(db);
        var execution = await dispatcher.ClaimNextAsync(DateTimeOffset.UtcNow, Lease, CancellationToken.None);
        Assert.NotNull(execution);
        var result = await RunnerFor(db, user, analyzer: analyzer).RunAsync(execution, CancellationToken.None);
        await dispatcher.CompleteAsync(execution, result, DateTimeOffset.UtcNow, CancellationToken.None);
        return result;
    }

    [Fact]
    public async Task TheAnalyzerWithoutAnApprovedProfileReturnsNothingAndNeverCallsTheService()
    {
        var service = new CountingService();
        var analyzer = new LeadAnalysisServiceAnalyzer(service);

        var result = await analyzer.AnalyzeAsync(
            new LeadAnalysisInput(Candidate("a"), null, ProductBrief()),
            CancellationToken.None);

        Assert.Null(result);
        Assert.Equal(0, service.Calls);
    }

    [Fact]
    public async Task TheAnalyzerPassesProductCandidateAndAllElevenProfileArrays()
    {
        var service = new CountingService();
        var analyzer = new LeadAnalysisServiceAnalyzer(service);
        var candidate = Candidate("a");

        await analyzer.AnalyzeAsync(new LeadAnalysisInput(candidate, Profile(), ProductBrief()), CancellationToken.None);

        var request = Assert.Single(service.Requests);
        Assert.Equal("Treasury Flow", request.Product.Name);
        Assert.Same(candidate, request.Candidate);
        Assert.Equal(["GB"], request.ApprovedIcp.Countries);
        Assert.Equal(["Financial Services"], request.ApprovedIcp.Industries);
        Assert.Equal([SourceType.Mock], request.ApprovedIcp.PlatformSuggestions);
        Assert.Equal(["manual cash consolidation"], request.ApprovedIcp.NeedSignals);
        Assert.Empty(request.ApprovedIcp.NegativeKeywords);
    }

    [Fact]
    public async Task MockAnalysisProducesBackendScoredLeadsWithProvenanceAndNullNeverZero()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user, Domain.Products.SalesModel.B2C);
        await ApproveIcpAsync(db, user, campaign.Id, Profile() with
        {
            PositiveKeywords = ["virtual card"],
            Industries = [],
            Countries = []
        });

        var result = await RunJobAsync(db, user, campaign.Id, new LeadAnalysisServiceAnalyzer(MockAnalysisService()));

        Assert.Equal(ResearchJobStatus.Completed, result.Status);
        var analyses = await db.LeadAnalyses.ToListAsync();
        Assert.Equal(result.LeadCount, analyses.Count);
        Assert.All(analyses, analysis =>
        {
            Assert.True(analysis.IsMock);
            Assert.Equal("mock", analysis.Provider);
            Assert.StartsWith("lead.analyze", analysis.PromptVersion, StringComparison.Ordinal);
            Assert.Equal("b2c-v1", analysis.WeightVersion);
            Assert.InRange(analysis.Confidence, 0, 100);
            // Score and category exist together (database CHECK) and come from the backend calculator.
            Assert.Equal(analysis.TotalScore is null, analysis.Category is null);
            Assert.DoesNotContain("\"totalScore\"", analysis.MetricsJson, StringComparison.OrdinalIgnoreCase);
        });
        Assert.Contains(analyses, analysis => analysis.TotalScore is not null);
        // The mock never invents price or timing evidence.
        Assert.All(analyses, analysis =>
            Assert.DoesNotContain("\"criterion\":\"price_fit\",\"value\":0", analysis.MetricsJson, StringComparison.Ordinal));
    }

    [Fact]
    public async Task CandidatesTheApprovedIcpExcludesAreStoredWithoutPayingForAnalysis()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user, Domain.Products.SalesModel.B2C);
        await ApproveIcpAsync(db, user, campaign.Id, Profile() with
        {
            PositiveKeywords = [],
            NegativeKeywords = ["virtual card"],
            Industries = [],
            Countries = []
        });
        var service = new CountingService();

        var result = await RunJobAsync(db, user, campaign.Id, new LeadAnalysisServiceAnalyzer(service));

        var excluded = await db.CampaignLeads.CountAsync(item => item.PrefilterDecision == "Excluded");
        Assert.Equal(ResearchJobStatus.Completed, result.Status);
        Assert.True(excluded > 0);
        Assert.Equal(result.LeadCount, excluded + service.Calls);
        Assert.Equal(service.Calls, await db.LeadAnalyses.CountAsync());
        Assert.Equal(excluded + service.Calls, await db.CampaignLeads.CountAsync());
    }

    [Fact]
    public async Task WithoutAnApprovedIcpTheRealAnalyzerStoresCandidatesUnanalysed()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = new CountingService();

        var result = await RunJobAsync(db, user, campaign.Id, new LeadAnalysisServiceAnalyzer(service));

        Assert.Equal(ResearchJobStatus.Completed, result.Status);
        Assert.True(result.LeadCount > 0);
        Assert.Equal(0, service.Calls);
        Assert.Empty(db.LeadAnalyses);
    }

    [Theory]
    [InlineData(LlmFailureKind.Timeout, ResearchJobStatus.Failed, ResearchJobErrorCode.Timeout, true)]
    [InlineData(LlmFailureKind.RateLimited, ResearchJobStatus.Failed, ResearchJobErrorCode.RateLimited, true)]
    [InlineData(LlmFailureKind.Transient, ResearchJobStatus.Failed, ResearchJobErrorCode.TransientProviderFailure, true)]
    [InlineData(LlmFailureKind.InvalidResponse, ResearchJobStatus.Failed, ResearchJobErrorCode.InvalidProviderResponse, false)]
    [InlineData(LlmFailureKind.Authentication, ResearchJobStatus.Blocked, ResearchJobErrorCode.PermissionDenied, false)]
    [InlineData(LlmFailureKind.InvalidRequest, ResearchJobStatus.Failed, ResearchJobErrorCode.InvalidProviderResponse, false)]
    [InlineData(LlmFailureKind.ProviderError, ResearchJobStatus.Failed, ResearchJobErrorCode.InvalidProviderResponse, false)]
    [InlineData(LlmFailureKind.BudgetExceeded, ResearchJobStatus.Failed, ResearchJobErrorCode.RateLimited, false)]
    public async Task EveryLlmFailureKindBecomesATypedSafeResearchJobError(
        LlmFailureKind kind,
        ResearchJobStatus expectedStatus,
        ResearchJobErrorCode expectedCode,
        bool expectedRetryable)
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var job = await JobsFor(db, user).StartAsync(
            campaign.Id,
            new ResearchJobStartRequest([SourceType.Mock]),
            CancellationToken.None);
        var retryAfter = kind == LlmFailureKind.RateLimited ? TimeSpan.FromSeconds(45) : (TimeSpan?)null;
        var before = DateTimeOffset.UtcNow;

        var dispatcher = new ResearchJobDispatcher(db);
        var execution = (await dispatcher.ClaimNextAsync(DateTimeOffset.UtcNow, Lease, CancellationToken.None))!;
        var result = await RunnerFor(db, user, analyzer: new FailingAnalyzer(new LlmProviderException(kind, retryAfter)))
            .RunAsync(execution, CancellationToken.None);
        await dispatcher.CompleteAsync(execution, result, DateTimeOffset.UtcNow, CancellationToken.None);

        var state = await JobsFor(db, user).GetAsync(campaign.Id, job.Id, CancellationToken.None);
        Assert.Equal(expectedStatus, state.Status);
        Assert.Equal(expectedCode, state.Error!.Code);
        Assert.Equal(expectedRetryable, state.Error.Retryable);
        Assert.Equal(retryAfter is not null, state.Error.RetryAfter is not null);
        if (retryAfter is not null)
            Assert.InRange(state.Error.RetryAfter!.Value, before.AddSeconds(44), before.AddMinutes(2));
        Assert.Equal(ResearchJobErrors.Message(expectedCode), state.Error.Message);
        var json = System.Text.Json.JsonSerializer.Serialize(state);
        Assert.DoesNotContain("llm_", json, StringComparison.OrdinalIgnoreCase);
    }

    private static global::LeadDiscovery.Application.Abstractions.AI.Icp.ProductBrief ProductBrief() => new()
    {
        Name = "Treasury Flow",
        SalesModel = global::LeadDiscovery.Application.Abstractions.AI.Icp.SalesModel.B2B
    };

    private sealed class CountingService : ILeadAnalysisService
    {
        public int Calls => Requests.Count;

        public List<LeadAnalysisRequest> Requests { get; } = [];

        public Task<LeadAnalysisResult> AnalyzeAsync(LeadAnalysisRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(Analysis([Metric(AnalysisCriterion.PurchaseIntent, 70, "ev-1")]));
        }
    }

    private sealed class FailingAnalyzer(LlmProviderException exception) : ILeadAnalyzer
    {
        public Task<LeadAnalysisResult?> AnalyzeAsync(LeadAnalysisInput input, CancellationToken cancellationToken) =>
            throw exception;
    }
}
