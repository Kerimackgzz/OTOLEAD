using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using IIcpSuggestionService = LeadDiscovery.Application.Abstractions.AI.Icp.IIcpSuggestionService;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Abstractions.Authentication;
using LeadDiscovery.Application.Icp;
using LeadDiscovery.Application.Leads;
using LeadDiscovery.Application.Research;
using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Domain.Products;
using LeadDiscovery.Infrastructure.AI.Icp;
using LeadDiscovery.Infrastructure.AI.Mock;
using LeadDiscovery.Infrastructure.Integrations;
using LeadDiscovery.Infrastructure.Persistence;
using LeadDiscovery.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace LeadDiscovery.Tests.Backend;

internal sealed class TestUser(Guid userId) : ICurrentUser
{
    public Guid UserId { get; } = userId;
}

internal static class BackendTestSupport
{
    public static readonly DateTimeOffset Now = new(2026, 10, 15, 9, 0, 0, TimeSpan.Zero);

    public static AppDbContext NewDb(string? name = null) => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(name ?? $"back03-{Guid.NewGuid():N}")
            .Options);

    public static async Task<Campaign> SeedCampaignAsync(
        AppDbContext db,
        Guid ownerUserId,
        SalesModel salesModel = SalesModel.B2B)
    {
        var product = new Product
        {
            Id = Guid.NewGuid(),
            OwnerUserId = ownerUserId,
            Name = "Treasury Flow",
            Description = "Cash visibility",
            SalesModel = salesModel,
            CreatedAt = Now,
            UpdatedAt = Now
        };
        var campaign = new Campaign
        {
            Id = Guid.NewGuid(),
            OwnerUserId = ownerUserId,
            ProductId = product.Id,
            Product = product,
            Name = "UK finance leaders",
            Status = CampaignStatus.Draft,
            CreatedAt = Now,
            UpdatedAt = Now
        };
        db.Products.Add(product);
        db.Campaigns.Add(campaign);
        await db.SaveChangesAsync();
        return campaign;
    }

    public static MockLlmProvider NewMockLlm() => new MockLlmProvider().UseIcpResponder();

    public static IcpSuggestionService SuggestionsOver(MockLlmProvider llm) => new(llm);

    public static IcpService IcpFor(AppDbContext db, Guid userId, IIcpSuggestionService? suggestions = null) => new(
        new TestUser(userId),
        new CampaignRepository(db),
        new IcpRepository(db),
        suggestions ?? SuggestionsOver(NewMockLlm()),
        db,
        TimeProvider.System);

    public static ResearchJobRunner RunnerFor(
        AppDbContext db,
        Guid userId,
        ICandidateSourceProvider? sources = null,
        ILeadAnalyzer? analyzer = null) => new(
        new TestUser(userId),
        new CampaignRepository(db),
        new IcpRepository(db),
        sources ?? new CandidateSourceProvider(new MockCandidateSource()),
        analyzer ?? new NoAnalysisLeadAnalyzer(),
        LeadsFor(db, userId),
        TimeProvider.System);

    public static ResearchJobService JobsFor(AppDbContext db, Guid userId) => new(
        new TestUser(userId),
        new CampaignRepository(db),
        new ResearchJobRepository(db),
        db,
        TimeProvider.System);

    public static LeadService LeadsFor(AppDbContext db, Guid userId) => new(
        new TestUser(userId),
        new CampaignRepository(db),
        new IcpRepository(db),
        new LeadRepository(db),
        db,
        TimeProvider.System);

    public static NormalizedIcpProfile Profile(
        string[]? countries = null,
        string[]? industries = null,
        string[]? negativeKeywords = null,
        string[]? companySizes = null,
        string[]? jobTitles = null) => new(
        ["Growth-stage finance teams"],
        countries ?? ["GB"],
        industries ?? ["Financial Services"],
        ["Fintech"],
        companySizes ?? [],
        jobTitles ?? [],
        ["cash visibility"],
        ["cash forecasting"],
        negativeKeywords ?? [],
        [SourceType.Mock],
        ["manual cash consolidation"]);

    public static async Task<ApprovedIcpResponse> ApproveIcpAsync(
        AppDbContext db,
        Guid userId,
        Guid campaignId,
        NormalizedIcpProfile? profile = null)
    {
        var service = IcpFor(db, userId);
        var proposal = await service.ProposeAsync(
            campaignId,
            new IcpProposeRequest(IcpProposalMode.Manual, null),
            CancellationToken.None);
        return await service.ApproveAsync(
            campaignId,
            new IcpApproveRequest(proposal.ProposalId, proposal.ProposalVersion, profile ?? Profile()),
            CancellationToken.None);
    }

    public static SourceCandidate Candidate(
        string externalId,
        string name = "Example Finance Ltd",
        SourceType sourceType = SourceType.Mock,
        string? industry = "Financial Services",
        string? location = "London, GB",
        string? sizeBand = "51-200",
        string? jobTitle = null,
        string? sourceUrl = "https://example.invalid/profiles/1",
        bool isMock = true,
        IReadOnlyList<string>? signals = null) => new()
        {
            SourceType = sourceType,
            SourceExternalId = externalId,
            SourceUrl = sourceUrl,
            DisplayName = name,
            CompanyName = name,
            JobTitle = jobTitle,
            Location = location,
            Industry = industry,
            CompanySizeBand = sizeBand,
            PublicSignals = (signals ?? ["Evaluating treasury automation"])
            .Select(text => new PublicSignal { Kind = PublicSignalKind.Post, Text = text })
            .ToArray(),
            CollectedAt = Now,
            IsMock = isMock
        };

    /// <summary>Builds an analysis with one metric per criterion; unlisted criteria are null with no evidence.</summary>
    public static LeadAnalysisResult Analysis(
        IEnumerable<(AnalysisCriterion Criterion, int? Value, string[] Evidence)> metrics,
        IEnumerable<string>? evidenceIds = null,
        bool isMock = true)
    {
        var given = metrics.ToDictionary(item => item.Criterion);
        var ids = (evidenceIds ?? given.Values.SelectMany(item => item.Evidence)).Distinct().ToArray();
        return new LeadAnalysisResult
        {
            Analysis = new LeadAnalysisOutput
            {
                Metrics = Enum.GetValues<AnalysisCriterion>()
                    .Select(criterion => given.TryGetValue(criterion, out var item)
                        ? new AnalysisMetric
                        {
                            Criterion = criterion,
                            Value = item.Value,
                            EvidenceIds = item.Evidence,
                            Summary = "Safe summary."
                        }
                        : new AnalysisMetric { Criterion = criterion, Value = null, EvidenceIds = [] })
                    .ToArray(),
                NeedSignals = ids.Length == 0
                    ? []
                    : [new AnalysisNeedSignal { Summary = "Manual cash consolidation", EvidenceIds = [ids[0]] }],
                Evidence = ids
                    .Select(id => new AnalysisEvidence
                    {
                        Id = id,
                        SourceType = SourceType.Mock,
                        Summary = $"Fixture evidence {id}.",
                        ObservedAt = null
                    })
                    .ToArray(),
                Uncertainties = ["Decision-maker identity is unavailable."],
                WhyFit = ["Clear treasury workflow need."],
                WhyNotHigher = ["No decision-authority evidence."],
                MissingData = ["Budget timing"],
                Summary = "Mock analysis based on fixture evidence."
            },
            Provenance = new AiProvenance("deterministic-mock", "mock-analysis-v1", "lead-analysis-v1", isMock, Now)
        };
    }

    public static (AnalysisCriterion, int?, string[]) Metric(AnalysisCriterion criterion, int? value, params string[] evidence) =>
        (criterion, value, evidence);

    public static LeadIngestionRequest Ingest(
        Guid campaignId,
        SourceCandidate candidate,
        LeadAnalysisResult? analysis = null) => new(campaignId, candidate, analysis);
}
