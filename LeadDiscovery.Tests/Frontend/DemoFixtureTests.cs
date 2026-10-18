using System.Text.Json;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Adapters.Demo;

namespace LeadDiscovery.Tests.Frontend;

public class DemoFixtureIntegrityTests
{
    private static async Task<List<LeadDetailDto>> AllLeads()
    {
        var source = TestSupport.NewDemoSource();
        var page = await source.GetLeadsAsync(DemoIds.FintechCampaign, new LeadQuery(PageSize: 100));
        var details = new List<LeadDetailDto>();
        foreach (var item in page.Items)
            details.Add(await source.GetLeadAsync(DemoIds.FintechCampaign, item.LeadId));
        return details;
    }

    [Fact]
    public async Task Fixture_loads_twelve_leads_across_all_five_categories()
    {
        var leads = await AllLeads();

        Assert.Equal(12, leads.Count);
        Assert.Equal(5, leads.Select(l => l.Score!.Category).Distinct().Count());
    }

    [Fact]
    public async Task Every_provider_output_is_marked_as_mock_and_no_real_links_are_invented()
    {
        var source = TestSupport.NewDemoSource();

        foreach (var lead in await AllLeads())
        {
            Assert.True(lead.Candidate.IsMock, $"{lead.Candidate.Id} aday isMock değil");
            Assert.True(lead.Analysis!.IsMock, $"{lead.Candidate.Id} analiz isMock değil");
            Assert.Null(lead.Candidate.SourceUrl);
            Assert.All(lead.Analysis.Evidence, e => Assert.Null(e.SourceUrl));
            Assert.Equal("deterministic-mock", lead.Analysis.Provider);
        }

        Assert.All((await source.GetCampaignsAsync()).Items, c => Assert.True(c.ContainsMockData));
        Assert.True((await source.GetCurrentIcpAsync(DemoIds.FintechCampaign)).AsProposal().IsMock);
        Assert.True((await source.GetCurrentIcpAsync(DemoIds.FintechCampaign)).AsApproved()!.IsMock);
    }

    [Fact]
    public async Task Scores_follow_the_v1_null_aware_formula()
    {
        foreach (var lead in await AllLeads())
        {
            var expected = V1ScoringReference.Compute(V1ScoringReference.B2cV1, lead.Analysis!.Metrics);

            Assert.Equal(expected.TotalScore, lead.Score!.TotalScore);
            Assert.Equal(expected.Category, lead.Score.Category);
            Assert.Equal(expected.Confidence, lead.Score.Confidence);
            Assert.Equal("b2c-v1", lead.Score.WeightVersion);
        }
    }

    [Fact]
    public async Task Fixture_exercises_null_metrics_and_null_is_not_zero()
    {
        var leads = await AllLeads();

        Assert.All(leads, l => Assert.Null(l.Analysis!.Metrics.Single(m => m.Criterion == "decision_authority").Value));
        // Null'u sıfır sayan hesap (v1'in yasakladığı) en az bir aday için farklı bir toplam üretirdi.
        Assert.Contains(leads, l => V1ScoringReference.NullAsZeroTotal(V1ScoringReference.B2cV1, l.Analysis!.Metrics) != l.Score!.TotalScore);
    }

    [Fact]
    public async Task Breakdown_has_every_criterion_and_effective_weights_are_renormalised()
    {
        foreach (var lead in await AllLeads())
        {
            var breakdown = lead.Score!.Breakdown;
            Assert.Equal(ContractEnums.AnalysisCriterion.Order(StringComparer.Ordinal), breakdown.Select(b => b.Criterion).Order(StringComparer.Ordinal));

            Assert.All(breakdown, b =>
            {
                var metric = lead.Analysis!.Metrics.Single(m => m.Criterion == b.Criterion);
                Assert.Equal(metric.Value, b.RawScore);
                if (b.RawScore is null)
                {
                    Assert.Equal(0m, b.Weight);
                    Assert.Null(b.WeightedScore);
                }
                else
                {
                    Assert.InRange(b.Weight, 0.0001m, 1m);
                    Assert.InRange(Math.Abs(b.WeightedScore!.Value - b.RawScore.Value * b.Weight), 0m, 0.011m);
                }
            });

            Assert.InRange(Math.Abs(breakdown.Sum(b => b.Weight) - 1m), 0m, 0.0005m);
            Assert.InRange(Math.Abs(breakdown.Sum(b => b.WeightedScore ?? 0m) - lead.Score.TotalScore!.Value), 0m, 0.6m);
            Assert.InRange(lead.Score.Confidence, 0, 100);
        }
    }

    [Fact]
    public async Task Evidence_ids_are_unique_and_every_reference_resolves()
    {
        foreach (var lead in await AllLeads())
        {
            var ids = lead.Analysis!.Evidence.Select(e => e.Id).ToList();
            Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());

            var references = lead.Analysis.Metrics.SelectMany(m => m.EvidenceIds).Concat(lead.Analysis.NeedSignals.SelectMany(n => n.EvidenceIds));
            Assert.All(references, id => Assert.Contains(id, ids));

            Assert.All(lead.Analysis.Metrics, m =>
            {
                if (m.Value is { } value) Assert.InRange(value, 0, 100);
                else Assert.Empty(m.EvidenceIds);     // kanıtsız ölçüt değer taşımaz
            });
        }
    }

    [Fact]
    public async Task Identifiers_are_guids_unique_and_consistent()
    {
        var leads = await AllLeads();

        Assert.Equal(leads.Count, leads.Select(l => l.Candidate.Id).Distinct().Count());
        Assert.All(leads, l =>
        {
            Assert.True(Guid.TryParse(l.Candidate.Id, out _));
            Assert.Equal(DemoIds.FintechCampaign, l.CampaignId);
        });

        var source = TestSupport.NewDemoSource();
        foreach (var campaign in (await source.GetCampaignsAsync()).Items)
        {
            Assert.True(Guid.TryParse(campaign.Id, out _));
            Assert.True(Guid.TryParse(campaign.Product.Id, out _));
            var product = await source.GetProductAsync(campaign.Product.Id);
            Assert.Equal(campaign.Product.Name, product.Name);
            Assert.Equal(campaign.Product.Country, product.Country);
        }
    }

    [Fact]
    public async Task Fixture_values_belong_to_the_contract_enums()
    {
        var source = TestSupport.NewDemoSource();

        foreach (var lead in await AllLeads())
        {
            Assert.Contains(lead.Candidate.SourceType, ContractEnums.SourceType);
            Assert.Contains(lead.Score!.Category!, ContractEnums.LeadCategory);
            Assert.Contains(lead.Prefilter.Decision, ContractEnums.PrefilterDecision);
            Assert.All(lead.Analysis!.Metrics, m => Assert.Contains(m.Criterion, ContractEnums.AnalysisCriterion));
            Assert.All(lead.Analysis.Evidence, e => Assert.Contains(e.SourceType, ContractEnums.SourceType));
        }

        var list = await source.GetLeadsAsync(DemoIds.FintechCampaign, new LeadQuery(PageSize: 100));
        Assert.All(list.Items, i => Assert.Contains(i.IntentLevel, ContractEnums.IntentLevel));

        foreach (var campaign in (await source.GetCampaignsAsync()).Items)
        {
            Assert.Contains(campaign.Status, ContractEnums.CampaignStatus);
            Assert.Contains(campaign.IcpStatus, ContractEnums.IcpStatusSummary);
            Assert.Contains(campaign.Product.SalesModel, ContractEnums.SalesModel);

            var icp = await source.GetCurrentIcpAsync(campaign.Id);
            Assert.Contains(icp.AsProposal().Status, ContractEnums.IcpStatus);
            Assert.Contains(icp.AsProposal().Mode, ContractEnums.IcpProposalMode);
            Assert.All(icp.AsProposal().Profile.PlatformSuggestions, p => Assert.Contains(p, ContractEnums.SourceType));
            Assert.All(icp.AsProposal().Profile.Countries, c => Assert.Matches("^[A-Z]{2}$", c));
        }
    }

    [Fact]
    public async Task Leads_needing_review_explain_why_and_others_do_not()
    {
        var leads = await AllLeads();

        var review = leads.Where(l => l.Prefilter.Decision == "NeedsReview").ToList();
        Assert.NotEmpty(review);
        Assert.All(review, l => Assert.False(string.IsNullOrWhiteSpace(l.Prefilter.ReviewReason)));
        Assert.All(leads.Except(review), l => Assert.Null(l.Prefilter.ReviewReason));
    }

    [Fact]
    public async Task Current_icp_is_one_flat_object_whose_status_and_nullables_follow_section_6_3()
    {
        var source = TestSupport.NewDemoSource();

        var approved = await source.GetCurrentIcpAsync(DemoIds.FintechCampaign);
        var proposed = await source.GetCurrentIcpAsync(DemoIds.B2BCampaign);

        Assert.Equal("Approved", approved.Status);
        Assert.NotNull(approved.ProfileVersion);
        Assert.NotNull(approved.ApprovedAt);
        Assert.Equal(DemoIds.FintechProposal, approved.ProposalId);
        Assert.Equal("Proposed", proposed.Status);
        Assert.Null(proposed.ProfileVersion);
        Assert.Null(proposed.ApprovedAt);
        Assert.Equal(DemoIds.B2BCampaign, proposed.CampaignId);
    }

    [Fact]
    public async Task Approved_icp_fixture_is_consistent_with_its_proposal()
    {
        var source = TestSupport.NewDemoSource();
        var current = await source.GetCurrentIcpAsync(DemoIds.FintechCampaign);
        var original = await source.GetIcpProposalAsync(DemoIds.FintechCampaign, DemoIds.FintechProposal);
        var approved = current.AsApproved()!;

        Assert.Equal(original.ProposalId, approved.ProposalId);
        Assert.Equal(current.AsProposal().ProposalVersion, approved.ProposalVersion);
        Assert.Equal(original.Revision + 1, approved.Revision);
        Assert.Equal("Approved", approved.Status);
        Assert.False(string.IsNullOrWhiteSpace(approved.ProfileVersion));
        Assert.NotEqual(approved.ProfileVersion, approved.ProposalVersion);
        // Onaylı negatif anahtar kelimeler = öneri + kullanıcının eklediği "reklam"; özgün öneri değişmez kalır.
        Assert.Contains("reklam", approved.Profile.NegativeKeywords);
        Assert.DoesNotContain("reklam", original.Profile.NegativeKeywords);
    }

    [Fact]
    public async Task Fixture_summaries_equal_the_state_derived_by_the_source()
    {
        // Fixture'daki kampanya özeti, kaynağın türettiği (icpStatus/leadCount/containsMockData) değerlerle aynı olmalı.
        using var stream = File.OpenRead(TestSupport.WebFile(DemoWorkspaceDataSource.FixturePath));
        using var json = JsonDocument.Parse(stream);
        var stored = json.RootElement.GetProperty("campaigns").EnumerateArray().ToDictionary(
            c => c.GetProperty("id").GetString()!,
            c => (c.GetProperty("icpStatus").GetString(), c.GetProperty("leadCount").GetInt32(), c.GetProperty("containsMockData").GetBoolean()));

        var derived = (await TestSupport.NewDemoSource().GetCampaignsAsync()).Items;

        Assert.Equal(stored.Count, derived.Count);
        Assert.All(derived, c => Assert.Equal(stored[c.Id], (c.IcpStatus, c.LeadCount, c.ContainsMockData)));
    }
}
