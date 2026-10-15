using System.Text.Json;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Application.Icp;
using LeadDiscovery.Application.Leads;
using Microsoft.EntityFrameworkCore;
using static LeadDiscovery.Tests.Backend.BackendTestSupport;

namespace LeadDiscovery.Tests.Backend;

public sealed class LeadServiceTests
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private static CampaignLeadFilter Filter(
        int? minScore = null,
        int? maxScore = null,
        LeadCategory[]? categories = null,
        SourceType[]? platforms = null,
        string[]? industries = null,
        string[]? locations = null,
        string? query = null,
        PrefilterDecision? prefilter = null,
        string sort = "score_desc",
        int page = 1,
        int pageSize = 20) => new(
        minScore,
        maxScore,
        categories ?? [],
        platforms ?? [],
        industries ?? [],
        locations ?? [],
        query,
        prefilter,
        sort,
        page,
        pageSize);

    private static LeadAnalysisResult Warm() => Analysis([
        Metric(AnalysisCriterion.PurchaseIntent, 80, "ev-1"),
        Metric(AnalysisCriterion.NeedSignal, null),
        Metric(AnalysisCriterion.ProductFit, 60, "ev-2")
    ]);

    private static LeadAnalysisResult Scored(int value) =>
        Analysis([Metric(AnalysisCriterion.PurchaseIntent, value, "ev-1")]);

    [Fact]
    public async Task PersistStoresCandidateEvidenceProvenanceAndBackendComputedScore()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);

        var detail = await LeadsFor(db, user).PersistAsync(
            Ingest(campaign.Id, Candidate("ext-1"), Warm()),
            CancellationToken.None);

        Assert.Equal(campaign.Id, detail.CampaignId);
        Assert.Equal(SourceType.Mock, detail.Candidate.SourceType);
        Assert.True(detail.Candidate.IsMock);
        Assert.Equal(["Evaluating treasury automation"], detail.Candidate.PublicSignals);
        Assert.Equal(PrefilterDecision.NeedsReview, detail.Prefilter.Decision);
        Assert.NotNull(detail.Analysis);
        Assert.True(detail.Analysis.IsMock);
        Assert.Equal("deterministic-mock", detail.Analysis.Provider);
        Assert.Equal("mock-analysis-v1", detail.Analysis.Model);
        Assert.Equal("lead-analysis-v1", detail.Analysis.PromptVersion);
        Assert.Equal(Now, detail.Analysis.AnalysedAt);
        Assert.Equal(["ev-1", "ev-2"], detail.Analysis.Evidence.Select(item => item.Id));
        var intent = detail.Analysis.Metrics.Single(metric => metric.Criterion == AnalysisCriterion.PurchaseIntent);
        Assert.Equal(["ev-1"], intent.EvidenceIds);
        var needSignal = detail.Analysis.Metrics.Single(metric => metric.Criterion == AnalysisCriterion.NeedSignal);
        Assert.Null(needSignal.Value);

        // B2B: intent .20 x80, product fit .15 x60 -> (16 + 9) / .35 = 71.4 -> 71
        Assert.NotNull(detail.Score);
        Assert.Equal(71, detail.Score.TotalScore);
        Assert.Equal(LeadCategory.Warm, detail.Score.Category);
        Assert.Equal(35, detail.Score.Confidence);
        Assert.Equal("b2b-v1", detail.Score.WeightVersion);
        Assert.Equal(9, detail.Score.Breakdown.Count);
        Assert.Null(detail.Score.Breakdown.Single(item => item.Criterion == AnalysisCriterion.NeedSignal).RawScore);
    }

    [Fact]
    public async Task PublicResponsesNeverExposeSourceIdentityOrSourceKey()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = LeadsFor(db, user);
        var detail = await service.PersistAsync(
            Ingest(campaign.Id, Candidate("secret-external-id-42"), Warm()),
            CancellationToken.None);
        var page = await service.ListAsync(campaign.Id, Filter(), CancellationToken.None);
        var json = JsonSerializer.Serialize(new { detail, page }, SerializerOptions);

        Assert.DoesNotContain("secret-external-id-42", json, StringComparison.Ordinal);
        Assert.DoesNotContain("sourceKey", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sourceExternalId", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SameLeadIsSharedAcrossCampaignsWithIndependentCampaignLeadRecords()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var first = await SeedCampaignAsync(db, user);
        var second = await SeedCampaignAsync(db, user);
        var service = LeadsFor(db, user);

        var inFirst = await service.PersistAsync(
            Ingest(first.Id, Candidate("shared"), Scored(90)),
            CancellationToken.None);
        var inSecond = await service.PersistAsync(
            Ingest(second.Id, Candidate("shared"), Scored(30)),
            CancellationToken.None);

        Assert.Equal(1, await db.Leads.CountAsync());
        Assert.Equal(2, await db.CampaignLeads.CountAsync());
        Assert.Equal(inFirst.Candidate.Id, inSecond.Candidate.Id);
        Assert.Equal(90, inFirst.Score!.TotalScore);
        Assert.Equal(30, inSecond.Score!.TotalScore);
        Assert.Equal(LeadCategory.Hot, inFirst.Score.Category);
        Assert.Equal(LeadCategory.Cold, inSecond.Score.Category);
    }

    [Fact]
    public async Task SameSourceIdentityForDifferentUsersCreatesSeparateLeads()
    {
        await using var db = NewDb();
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();
        var aliceCampaign = await SeedCampaignAsync(db, alice);
        var bobCampaign = await SeedCampaignAsync(db, bob);

        var forAlice = await LeadsFor(db, alice).PersistAsync(
            Ingest(aliceCampaign.Id, Candidate("same-key")),
            CancellationToken.None);
        var forBob = await LeadsFor(db, bob).PersistAsync(
            Ingest(bobCampaign.Id, Candidate("same-key")),
            CancellationToken.None);

        Assert.NotEqual(forAlice.Candidate.Id, forBob.Candidate.Id);
        Assert.Equal(2, await db.Leads.CountAsync());
    }

    [Fact]
    public async Task PersistingTheSameCandidateAgainUpdatesInsteadOfDuplicating()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = LeadsFor(db, user);
        await service.PersistAsync(Ingest(campaign.Id, Candidate("dup"), Scored(40)), CancellationToken.None);

        var updated = await service.PersistAsync(
            Ingest(campaign.Id, Candidate("dup", signals: ["New signal"]), Scored(85)),
            CancellationToken.None);

        Assert.Equal(1, await db.Leads.CountAsync());
        Assert.Equal(1, await db.CampaignLeads.CountAsync());
        Assert.Equal(1, await db.LeadAnalyses.CountAsync());
        Assert.Equal(1, await db.LeadSignals.CountAsync());
        Assert.Equal(["New signal"], updated.Candidate.PublicSignals);
        Assert.Equal(85, updated.Score!.TotalScore);
    }

    [Fact]
    public async Task PrefilterUsesApprovedIcpAndPreservesMissingDataAsNeedsReview()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        await ApproveIcpAsync(
            db,
            user,
            campaign.Id,
            Profile(negativeKeywords: ["student project"], companySizes: ["51-200"]));
        var service = LeadsFor(db, user);

        var included = await service.PersistAsync(Ingest(campaign.Id, Candidate("a")), CancellationToken.None);
        var excludedByIndustry = await service.PersistAsync(
            Ingest(campaign.Id, Candidate("b", industry: "Agriculture")),
            CancellationToken.None);
        var excludedByKeyword = await service.PersistAsync(
            Ingest(campaign.Id, Candidate("c", signals: ["A student project"])),
            CancellationToken.None);
        var needsReview = await service.PersistAsync(
            Ingest(campaign.Id, Candidate("d", sizeBand: null)),
            CancellationToken.None);

        Assert.Equal(PrefilterDecision.Included, included.Prefilter.Decision);
        Assert.Equal(PrefilterDecision.Excluded, excludedByIndustry.Prefilter.Decision);
        Assert.Equal(PrefilterDecision.Excluded, excludedByKeyword.Prefilter.Decision);
        Assert.Equal(PrefilterDecision.NeedsReview, needsReview.Prefilter.Decision);
        Assert.NotNull(needsReview.Prefilter.ReviewReason);
        Assert.Null(included.Analysis);
        Assert.Null(included.Score);
    }

    [Fact]
    public async Task CampaignWithoutAnApprovedIcpMarksEveryLeadNeedsReview()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        await IcpFor(db, user).ProposeAsync(
            campaign.Id,
            new IcpProposeRequest(IcpProposalMode.Manual, null),
            CancellationToken.None);

        var detail = await LeadsFor(db, user).PersistAsync(
            Ingest(campaign.Id, Candidate("a")),
            CancellationToken.None);

        Assert.Equal(PrefilterDecision.NeedsReview, detail.Prefilter.Decision);
    }

    [Fact]
    public async Task AnalysisWithAllNullMetricsKeepsTheLeadUnscored()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);

        var detail = await LeadsFor(db, user).PersistAsync(
            Ingest(campaign.Id, Candidate("a"), Analysis([])),
            CancellationToken.None);

        Assert.Null(detail.Score!.TotalScore);
        Assert.Null(detail.Score.Category);
        Assert.Equal(0, detail.Score.Confidence);
    }

    [Fact]
    public async Task ListFiltersSortsPagesAndKeepsFacetsUnfiltered()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = LeadsFor(db, user);
        await service.PersistAsync(Ingest(campaign.Id, Candidate("1", "Alpha Ltd", industry: "SaaS", location: "London, GB"), Scored(90)), CancellationToken.None);
        await service.PersistAsync(Ingest(campaign.Id, Candidate("2", "Beta Ltd", industry: "Banking", location: "Berlin, DE"), Scored(70)), CancellationToken.None);
        await service.PersistAsync(Ingest(campaign.Id, Candidate("3", "Gamma Ltd", industry: "SaaS", location: "London, GB"), Scored(30)), CancellationToken.None);
        await service.PersistAsync(Ingest(campaign.Id, Candidate("4", "Delta Ltd", industry: "SaaS", location: "Paris, FR")), CancellationToken.None);

        var all = await service.ListAsync(campaign.Id, Filter(), CancellationToken.None);
        Assert.Equal(4, all.TotalCount);
        Assert.Equal(["Alpha Ltd", "Beta Ltd", "Gamma Ltd", "Delta Ltd"], all.Items.Select(item => item.Candidate.DisplayName));
        Assert.Null(all.Items[3].Score);

        var ascending = await service.ListAsync(campaign.Id, Filter(sort: "score_asc"), CancellationToken.None);
        Assert.Equal(["Gamma Ltd", "Beta Ltd", "Alpha Ltd", "Delta Ltd"], ascending.Items.Select(item => item.Candidate.DisplayName));

        var byName = await service.ListAsync(campaign.Id, Filter(sort: "name_asc"), CancellationToken.None);
        Assert.Equal("Alpha Ltd", byName.Items[0].Candidate.DisplayName);

        var filtered = await service.ListAsync(
            campaign.Id,
            Filter(minScore: 50, industries: ["saas"], categories: [LeadCategory.Hot, LeadCategory.Warm]),
            CancellationToken.None);
        Assert.Equal(["Alpha Ltd"], filtered.Items.Select(item => item.Candidate.DisplayName));
        Assert.Equal(1, filtered.TotalCount);
        // Facets ignore the active filters (v1 section 10).
        Assert.Equal(4, filtered.Facets.Platforms.Single().Count);
        Assert.Equal(["Banking", "SaaS"], filtered.Facets.Industries.Select(item => item.Value));
        Assert.Equal(3, filtered.Facets.Locations.Count);

        var query = await service.ListAsync(campaign.Id, Filter(query: "gamma"), CancellationToken.None);
        Assert.Single(query.Items);

        var unscored = await service.ListAsync(campaign.Id, Filter(minScore: 0), CancellationToken.None);
        Assert.Equal(3, unscored.TotalCount);

        var secondPage = await service.ListAsync(campaign.Id, Filter(page: 2, pageSize: 3), CancellationToken.None);
        Assert.Equal(4, secondPage.TotalCount);
        Assert.Equal(3, secondPage.PageSize);
        Assert.Single(secondPage.Items);
    }

    [Fact]
    public async Task ListRejectsInvalidFilterValues()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = LeadsFor(db, user);

        foreach (var filter in new[]
        {
            Filter(page: 0),
            Filter(pageSize: 101),
            Filter(minScore: -1),
            Filter(minScore: 60, maxScore: 40),
            Filter(sort: "random"),
            Filter(query: new string('x', 201)),
            Filter(categories: [(LeadCategory)42]),
            Filter(platforms: [(SourceType)42])
        })
        {
            await Assert.ThrowsAsync<RequestValidationException>(
                () => service.ListAsync(campaign.Id, filter, CancellationToken.None));
        }
    }

    [Fact]
    public async Task ListAndDetailAreTenantAndCampaignScoped()
    {
        await using var db = NewDb();
        var owner = Guid.NewGuid();
        var intruder = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, owner);
        var otherCampaign = await SeedCampaignAsync(db, owner);
        var detail = await LeadsFor(db, owner).PersistAsync(
            Ingest(campaign.Id, Candidate("a"), Scored(50)),
            CancellationToken.None);
        var leadId = detail.Candidate.Id;

        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => LeadsFor(db, intruder).ListAsync(campaign.Id, Filter(), CancellationToken.None));
        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => LeadsFor(db, intruder).GetAsync(campaign.Id, leadId, CancellationToken.None));
        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => LeadsFor(db, owner).GetAsync(otherCampaign.Id, leadId, CancellationToken.None));
        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => LeadsFor(db, owner).GetAsync(campaign.Id, Guid.NewGuid(), CancellationToken.None));
        await Assert.ThrowsAsync<ResourceNotFoundException>(() => LeadsFor(db, intruder).PersistAsync(
            Ingest(campaign.Id, Candidate("x")),
            CancellationToken.None));

        var other = await LeadsFor(db, owner).ListAsync(otherCampaign.Id, Filter(), CancellationToken.None);
        Assert.Empty(other.Items);
        Assert.Equal(0, other.TotalCount);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.invalid/file")]
    [InlineData("https://user:secret@example.invalid/profile")]
    [InlineData("/relative/path")]
    public async Task PersistRejectsUnsafeSourceUrls(string url)
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);

        var exception = await Assert.ThrowsAsync<RequestValidationException>(() => LeadsFor(db, user).PersistAsync(
            Ingest(campaign.Id, Candidate("a", sourceUrl: url)),
            CancellationToken.None));

        Assert.Contains("candidate.sourceUrl", exception.Errors.Keys);
        Assert.Empty(db.Leads);
    }

    [Fact]
    public async Task PersistRejectsAnalysisWithDanglingEvidenceWithoutSavingAnything()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var broken = Analysis([Metric(AnalysisCriterion.PurchaseIntent, 80, "ghost")], evidenceIds: ["ev-1"]);

        await Assert.ThrowsAsync<RequestValidationException>(() => LeadsFor(db, user).PersistAsync(
            Ingest(campaign.Id, Candidate("a"), broken),
            CancellationToken.None));

        Assert.Empty(db.LeadAnalyses);
    }
}
