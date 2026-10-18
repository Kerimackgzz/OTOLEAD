using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Common;
using LeadDiscovery.Web.ViewModels.Leads;

namespace LeadDiscovery.Tests.Frontend;

public class LeadWorkspacePresenterTests
{
    private static LeadWorkspacePresenter NewPresenter() => new(TestSupport.NewDemoSource());

    private static Task<LeadWorkspaceViewModel?> Workspace(LeadQueryViewModel? query = null, string campaignId = DemoIds.FintechCampaign) =>
        NewPresenter().LeadWorkspaceAsync(campaignId, query ?? new LeadQueryViewModel());

    [Fact]
    public async Task Ready_state_uses_v1_page_envelope_and_campaign_context()
    {
        var model = (await Workspace())!;

        Assert.Equal(LeadListState.Ready, model.State);
        Assert.True(model.IsDemo);
        Assert.Equal((1, 20, 12, 12), (model.Page, model.PageSize, model.TotalCount, model.UnfilteredCount));
        Assert.Equal(12, model.Rows.Count);
        Assert.Equal(DemoIds.Lead(1), model.Selected!.Id);
        Assert.Equal(DemoIds.FintechCampaign, model.Selected.CampaignId);
        Assert.Equal(Enumerable.Range(1, 12), model.Rows.Select(row => row.Rank));
    }

    [Fact]
    public async Task Selection_must_belong_to_the_current_campaign_page()
    {
        var selected = (await Workspace(new LeadQueryViewModel { Selected = DemoIds.Lead(5) }))!;
        var tampered = (await Workspace(new LeadQueryViewModel { Selected = DemoIds.Unknown }))!;

        Assert.Equal(DemoIds.Lead(5), selected.Selected!.Id);
        Assert.Equal(DemoIds.Lead(1), tampered.Selected!.Id);
    }

    [Fact]
    public async Task Empty_filter_result_is_not_confused_with_empty_campaign_and_keeps_unfiltered_facets()
    {
        var noMatches = (await Workspace(new LeadQueryViewModel { Q = "bulunmayacak" }))!;
        var noData = (await Workspace(campaignId: DemoIds.B2BCampaign))!;

        Assert.Equal(LeadListState.NoMatches, noMatches.State);
        Assert.Equal(12, noMatches.UnfilteredCount);
        Assert.NotEmpty(noMatches.PlatformOptions);
        Assert.Equal(LeadListState.NoData, noData.State);
        Assert.Equal(0, noData.UnfilteredCount);
    }

    [Fact]
    public async Task Source_failure_becomes_safe_error_state_without_raw_exception_text()
    {
        var model = (await Workspace(new LeadQueryViewModel { DemoState = "error" }))!;

        Assert.Equal(LeadListState.Error, model.State);
        Assert.Equal(LeadWorkspacePresenter.ListUnavailableMessage, model.ErrorMessage);
        Assert.DoesNotContain("DEMO:", model.ErrorMessage, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(model.ErrorReference));
    }

    [Fact]
    public async Task Unknown_or_cross_tenant_campaign_yields_same_not_found_result()
    {
        Assert.Null(await Workspace(campaignId: DemoIds.Unknown));
    }

    [Fact]
    public async Task Rows_preserve_backend_score_category_prefilter_and_mock_provenance()
    {
        var model = (await Workspace())!;
        var first = model.Rows[0];
        var review = model.Rows.First(row => row.PrefilterDecision == "NeedsReview");

        Assert.Equal((92, LeadCategory.Hot, 88), (first.Score, first.Category, first.Confidence));
        Assert.Contains("Reddit (örnek)", first.SubLine, StringComparison.Ordinal);
        Assert.True(first.IsMock);
        Assert.True(review.ReviewRequired);
        Assert.False(string.IsNullOrWhiteSpace(review.ReviewReason));
    }

    [Fact]
    public async Task Detail_maps_typed_breakdown_metrics_evidence_and_provenance_without_recalculating_score()
    {
        var detail = (await NewPresenter().LeadDetailAsync(DemoIds.FintechCampaign, DemoIds.Lead(1)))!;

        Assert.Equal((92, LeadCategory.Hot, 88, "Yüksek"), (detail.Score, detail.Category, detail.Confidence, detail.ConfidenceLevel));
        Assert.Equal(9, detail.Breakdown.Count);
        Assert.Equal(9, detail.Metrics.Count);
        Assert.All(detail.Breakdown, item => Assert.InRange(item.Weight, 0m, 1m));
        Assert.NotEmpty(detail.Evidence);
        Assert.Contains(detail.Evidence, evidence => evidence.ObservedText == "28 Eyl 2026 09:10 UTC");
        Assert.All(detail.Metrics.SelectMany(metric => metric.EvidenceIds), id => Assert.Contains(detail.Evidence, evidence => evidence.Id == id));
        Assert.Equal("b2c-v1", detail.WeightVersion);
        Assert.Equal("deterministic-mock", detail.Provider);
        Assert.True(detail.CandidateIsMock);
        Assert.True(detail.AnalysisIsMock);
    }

    [Fact]
    public async Task Null_metrics_and_score_remain_missing_instead_of_becoming_zero()
    {
        var presenter = new LeadWorkspacePresenter(TestSupport.NewDemoSourceWith(root => TestSupport.MakeUnscored(root, 12)));
        var detail = (await presenter.LeadDetailAsync(DemoIds.FintechCampaign, DemoIds.Lead(12)))!;

        Assert.Null(detail.Score);
        Assert.Equal(LeadCategory.Unknown, detail.Category);
        Assert.Contains(detail.Metrics, metric => metric.Value is null && metric.EvidenceIds.Count == 0);
        Assert.Contains(detail.Breakdown, item => item.RawScore is null && item.WeightedScore is null);
    }

    [Fact]
    public async Task Unsafe_source_links_are_removed_but_safe_https_links_survive()
    {
        var source = TestSupport.NewDemoSource();
        var original = await source.GetLeadAsync(DemoIds.FintechCampaign, DemoIds.Lead(1));
        var evidence = original.Analysis!.Evidence.Select((item, index) => item with
        {
            SourceUrl = index == 0
                ? "javascript:alert(document.cookie)"
                : index == 1 ? "https://user:password@example.org/evidence" : "https://example.org/evidence"
        }).ToList();
        var mapped = LeadMapper.ToDetail(original with
        {
            Candidate = original.Candidate with { SourceUrl = "data:text/html,unsafe" },
            Analysis = original.Analysis with { Evidence = evidence }
        });

        Assert.Null(mapped.SourceUrl);
        Assert.Null(mapped.Evidence[0].SourceUrl);
        Assert.Null(mapped.Evidence[1].SourceUrl);
        Assert.All(mapped.Evidence.Skip(2), item => Assert.Equal("https://example.org/evidence", item.SourceUrl));
    }

    [Fact]
    public async Task Missing_evidence_reference_is_rejected_before_rendering()
    {
        var source = TestSupport.NewDemoSource();
        var original = await source.GetLeadAsync(DemoIds.FintechCampaign, DemoIds.Lead(1));
        var badMetric = original.Analysis!.Metrics[0] with { EvidenceIds = ["missing-evidence"] };
        var invalid = original with { Analysis = original.Analysis with { Metrics = [badMetric, .. original.Analysis.Metrics.Skip(1)] } };

        Assert.Throws<InvalidDataException>(() => LeadMapper.ToDetail(invalid));
    }

    [Fact]
    public async Task Unanalysed_lead_maps_to_a_not_analysed_state_without_inventing_scores_or_evidence()
    {
        var presenter = new LeadWorkspacePresenter(TestSupport.NewDemoSourceWith(root => TestSupport.MakeUnanalysed(root, 3)));

        var detail = (await presenter.LeadDetailAsync(DemoIds.FintechCampaign, DemoIds.Lead(3)))!;
        var workspace = (await presenter.LeadWorkspaceAsync(DemoIds.FintechCampaign, new LeadQueryViewModel()))!;
        var row = workspace.Rows.Single(r => r.Id == DemoIds.Lead(3));

        Assert.False(detail.Analysed);
        Assert.Null(detail.Score);
        Assert.Empty(detail.Metrics);
        Assert.Empty(detail.Breakdown);
        Assert.Empty(detail.Evidence);
        Assert.False(row.Analysed);
        Assert.Null(row.Score);
        Assert.Equal(string.Empty, row.Summary);
        Assert.Equal(LeadListState.Ready, workspace.State);
    }

    [Fact]
    public async Task Analysis_without_score_or_score_without_analysis_is_an_inconsistent_response()
    {
        var original = await TestSupport.NewDemoSource().GetLeadAsync(DemoIds.FintechCampaign, DemoIds.Lead(1));

        Assert.Throws<InvalidDataException>(() => LeadMapper.ToDetail(original with { Score = null }));
        Assert.Throws<InvalidDataException>(() => LeadMapper.ToDetail(original with { Analysis = null }));
    }

    [Fact]
    public async Task Detail_exposes_the_analysis_summary()
    {
        var detail = (await NewPresenter().LeadDetailAsync(DemoIds.FintechCampaign, DemoIds.Lead(1)))!;

        Assert.True(detail.Analysed);
        Assert.False(string.IsNullOrWhiteSpace(detail.Summary));
    }

    [Fact]
    public async Task Unknown_lead_yields_null_in_the_same_way_as_cross_campaign_lead()
    {
        Assert.Null(await NewPresenter().LeadDetailAsync(DemoIds.FintechCampaign, DemoIds.Unknown));
        Assert.Null(await NewPresenter().LeadDetailAsync(DemoIds.B2BCampaign, DemoIds.Lead(1)));
    }
}
