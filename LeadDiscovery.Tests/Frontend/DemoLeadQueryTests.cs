using LeadDiscovery.Web.ViewModels.Adapters;

namespace LeadDiscovery.Tests.Frontend;

/// <summary>v1 §10 lead sorgusu: filtreler, sıralama, sayfalama, facet'ler ve doğrulama.</summary>
public class DemoLeadQueryTests
{
    private static Task<LeadPageDto> Query(LeadQuery q) => TestSupport.NewDemoSource().GetLeadsAsync(DemoIds.FintechCampaign, q);

    private static int?[] Scores(LeadPageDto page) => page.Items.Select(i => i.Score!.TotalScore).ToArray();

    private static async Task<ContractProblemException> Rejected(LeadQuery q) =>
        await Assert.ThrowsAsync<ContractProblemException>(() => Query(q));

    [Fact]
    public async Task Default_order_is_highest_score_first_and_the_default_page_size_is_twenty()
    {
        var page = await Query(new LeadQuery());

        Assert.Equal(12, page.TotalCount);
        Assert.Equal(20, page.PageSize);
        Assert.Equal(new int?[] { 92, 87, 84, 78, 69, 66, 54, 47, 38, 33, 24, 12 }, Scores(page));
    }

    [Fact]
    public async Task Paging_slices_after_filtering_and_a_page_beyond_the_end_is_empty()
    {
        var first = await Query(new LeadQuery(PageSize: 10));
        var second = await Query(new LeadQuery(Page: 2, PageSize: 10));
        var beyond = await Query(new LeadQuery(Page: 99, PageSize: 10));

        Assert.Equal(10, first.Items.Count);
        Assert.Equal(new int?[] { 24, 12 }, Scores(second));
        Assert.Empty(beyond.Items);
        Assert.Equal(12, beyond.TotalCount);       // toplam, sayfalamadan önceki sayıdır
        Assert.Equal(99, beyond.Page);
    }

    [Fact]
    public async Task Sorting_by_ascending_score_name_and_date()
    {
        Assert.Equal(new int?[] { 12, 24, 33 }, Scores(await Query(new LeadQuery(Sort: "score_asc", PageSize: 3))));

        var byName = (await Query(new LeadQuery(Sort: "name_asc"))).Items.Select(i => i.Candidate.DisplayName).ToList();
        Assert.Equal(byName.OrderBy(n => n, StringComparer.OrdinalIgnoreCase), byName);

        var byDate = (await Query(new LeadQuery(Sort: "date_desc"))).Items.Select(i => i.Candidate.CollectedAt).ToList();
        Assert.Equal(byDate.OrderByDescending(d => d), byDate);
    }

    [Fact]
    public async Task Every_sort_uses_ordinal_lead_id_as_the_final_tie_breaker()
    {
        var source = TestSupport.NewDemoSourceWith(root =>
        {
            TestSupport.CloneLeads(root, 1);
            var items = root["leads"]![0]!["items"]!.AsArray();
            items[^1]!["detail"]!["candidate"]!["displayName"] = items[0]!["detail"]!["candidate"]!["displayName"]!.GetValue<string>();
        });
        var tiedIds = new[] { DemoIds.Lead(1), DemoIds.Lead(100) };

        foreach (var sort in ContractEnums.LeadSort)
        {
            var page = await source.GetLeadsAsync(DemoIds.FintechCampaign, new LeadQuery(Sort: sort, PageSize: 100));
            Assert.Equal(tiedIds, page.Items.Select(item => item.LeadId).Where(tiedIds.Contains));
        }
    }

    [Theory]
    [InlineData(60, 100, new[] { 92, 87, 84, 78, 69, 66 })]
    [InlineData(40, 60, new[] { 54, 47 })]
    [InlineData(0, 20, new[] { 12 })]
    [InlineData(92, 92, new[] { 92 })]
    public async Task Score_range_is_inclusive(int min, int max, int[] expected)
    {
        Assert.Equal(expected.Cast<int?>(), Scores(await Query(new LeadQuery(MinScore: min, MaxScore: max))));
    }

    [Fact]
    public async Task Category_filter_combines_with_or_inside_the_group()
    {
        Assert.Equal(new int?[] { 92, 87, 84, 12 }, Scores(await Query(new LeadQuery(Category: ["Hot", "OutOfScope"]))));
    }

    [Fact]
    public async Task Different_filter_groups_combine_with_and()
    {
        var page = await Query(new LeadQuery(Category: ["Hot", "Warm"], Platform: ["Reddit"], Location: ["Londra, GB"]));

        Assert.All(page.Items, i =>
        {
            Assert.Equal("Reddit", i.Candidate.SourceType);
            Assert.Equal("Londra, GB", i.Candidate.Location);
            Assert.Contains(i.Score!.Category!, new[] { "Hot", "Warm" });
        });
        Assert.Equal(new int?[] { 92, 78 }, Scores(page));
    }

    [Fact]
    public async Task Industry_and_location_filters()
    {
        Assert.Equal(new int?[] { 87, 54, 24 }, Scores(await Query(new LeadQuery(Industry: ["Bütçe uygulaması"]))));
        Assert.Equal(new int?[] { 38 }, Scores(await Query(new LeadQuery(Location: ["Belfast, GB"]))));
    }

    [Fact]
    public async Task Leads_without_location_never_match_a_location_filter()
    {
        var page = await Query(new LeadQuery(Location: ["Londra, GB", "Manchester, GB", "Edinburgh, GB", "Leeds, GB", "Belfast, GB", "Bristol, GB"]));

        Assert.All(page.Items, i => Assert.NotNull(i.Candidate.Location));
        Assert.Equal(10, page.TotalCount);      // konumu olmayan 2 aday (lead 8 ve 10) hariç
    }

    [Theory]
    [InlineData("gezgin", 1)]
    [InlineData("DEMO_GEZGİN_01", 1)]       // büyük/küçük harf duyarsız (Türkçe İ/i dahil)
    [InlineData("demo_butce", 2)]
    [InlineData("döviz", 0)]                // v1: yalnızca görünen ad, şirket ve unvan aranır; özet/sinyal aranmaz
    [InlineData("zzzz", 0)]
    public async Task Text_search_covers_display_name_company_and_title_only(string text, int expectedCount)
    {
        Assert.Equal(expectedCount, (await Query(new LeadQuery(Q: text))).TotalCount);
    }

    [Fact]
    public async Task Prefilter_decision_filter_selects_leads_that_need_review()
    {
        var page = await Query(new LeadQuery(PrefilterDecision: "NeedsReview"));

        Assert.Equal(2, page.TotalCount);
        Assert.All(page.Items, i =>
        {
            Assert.Equal("NeedsReview", i.PrefilterDecision);
            Assert.False(string.IsNullOrWhiteSpace(i.ReviewReason));
        });
    }

    [Fact]
    public async Task Facets_come_from_the_whole_campaign_not_the_filtered_set()
    {
        var page = await Query(new LeadQuery(Category: ["OutOfScope"]));

        Assert.Equal(1, page.TotalCount);
        Assert.Equal(new[] { "IndustryForum", "Reddit" }, page.Facets.Platforms.Select(f => f.Value));
        Assert.Equal(12, page.Facets.Platforms.Sum(f => f.Count));
        Assert.Contains(page.Facets.Industries, f => f.Value == "Seyahat kartı");
        Assert.Equal(10, page.Facets.Locations.Sum(f => f.Count));       // konumu olmayan 2 aday facet'e girmez
        Assert.All(page.Facets.Locations, f => Assert.False(string.IsNullOrEmpty(f.Value)));
    }

    [Fact]
    public async Task Unanalysed_leads_have_null_score_and_summary_in_the_list_and_null_analysis_and_score_in_the_detail()
    {
        var source = TestSupport.NewDemoSourceWith(root => TestSupport.MakeUnanalysed(root, 12));

        var page = await source.GetLeadsAsync(DemoIds.FintechCampaign, new LeadQuery(PageSize: 100));
        var item = page.Items.Single(i => i.LeadId == DemoIds.Lead(12));
        var detail = await source.GetLeadAsync(DemoIds.FintechCampaign, DemoIds.Lead(12));

        Assert.Null(item.Score);
        Assert.Null(item.PrimarySignal);
        Assert.Null(item.AnalysisSummary);
        Assert.Null(detail.Analysis);
        Assert.Null(detail.Score);
        Assert.NotNull(detail.Candidate);
        Assert.NotNull(detail.Prefilter);
        Assert.Equal(page.Items[^1].LeadId, item.LeadId);                                   // analizsizler en sonda
        Assert.Equal(11, (await source.GetLeadsAsync(DemoIds.FintechCampaign, new LeadQuery(MinScore: 0))).TotalCount);
        Assert.Empty((await source.GetLeadsAsync(DemoIds.FintechCampaign, new LeadQuery(Category: ["OutOfScope"]))).Items);
    }

    [Fact]
    public async Task List_analysis_summary_comes_from_the_detail_analysis_summary()
    {
        var source = TestSupport.NewDemoSource();

        var page = await source.GetLeadsAsync(DemoIds.FintechCampaign, new LeadQuery(PageSize: 100));
        foreach (var item in page.Items)
        {
            var detail = await source.GetLeadAsync(DemoIds.FintechCampaign, item.LeadId);
            Assert.False(string.IsNullOrWhiteSpace(detail.Analysis!.Summary));
            Assert.Equal(detail.Analysis.Summary, item.AnalysisSummary);
        }
    }

    [Fact]
    public async Task Unscored_leads_do_not_match_a_score_filter_and_sort_last()
    {
        var source = TestSupport.NewDemoSourceWith(root =>
        {
            var lead = root["leads"]![0]!["items"]![11]!["detail"]!;
            foreach (var metric in lead["analysis"]!["metrics"]!.AsArray())
            {
                metric!["value"] = null;
                metric["evidenceIds"] = new System.Text.Json.Nodes.JsonArray();
            }

            lead["score"]!["totalScore"] = null;
            lead["score"]!["category"] = null;
            lead["score"]!["confidence"] = 0;
        });

        var all = await source.GetLeadsAsync(DemoIds.FintechCampaign, new LeadQuery(PageSize: 100));
        var ranged = await source.GetLeadsAsync(DemoIds.FintechCampaign, new LeadQuery(MinScore: 0));
        var ascending = await source.GetLeadsAsync(DemoIds.FintechCampaign, new LeadQuery(Sort: "score_asc", PageSize: 100));

        Assert.Equal(12, all.TotalCount);
        Assert.Null(all.Items[^1].Score!.TotalScore);           // azalan sırada puansız en sonda
        Assert.Null(all.Items[^1].Score!.Category);
        Assert.Equal(11, ranged.TotalCount);                    // skor filtresi puansızı eşleştirmez
        Assert.Null(ascending.Items[^1].Score!.TotalScore);      // artan sırada da en sonda
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task Paging_bounds_are_validated_with_camel_case_field_paths(int page, int pageSize)
    {
        var problem = await Rejected(new LeadQuery(Page: page, PageSize: pageSize));

        Assert.Equal(ProblemKind.Validation, problem.Kind);
        Assert.Contains(problem.Errors.Keys, k => k is "page" or "pageSize");
    }

    [Fact]
    public async Task Invalid_filters_are_rejected_instead_of_silently_ignored()
    {
        Assert.Contains("maxScore", (await Rejected(new LeadQuery(MinScore: 80, MaxScore: 20))).Errors.Keys);
        Assert.Contains("minScore", (await Rejected(new LeadQuery(MinScore: 101))).Errors.Keys);
        Assert.Contains("sort", (await Rejected(new LeadQuery(Sort: "does-not-exist"))).Errors.Keys);
        Assert.Contains("category", (await Rejected(new LeadQuery(Category: ["Lukewarm"]))).Errors.Keys);
        Assert.Contains("platform", (await Rejected(new LeadQuery(Platform: ["Reddit (örnek)"]))).Errors.Keys);
        Assert.Contains("prefilterDecision", (await Rejected(new LeadQuery(PrefilterDecision: "Maybe"))).Errors.Keys);
        Assert.Contains("q", (await Rejected(new LeadQuery(Q: new string('a', 201)))).Errors.Keys);
    }

    [Fact]
    public async Task Unknown_campaign_is_a_404_problem_not_an_empty_page()
    {
        var problem = await Assert.ThrowsAsync<ContractProblemException>(() => TestSupport.NewDemoSource().GetLeadsAsync(DemoIds.Unknown, new LeadQuery()));

        Assert.Equal(ProblemKind.NotFound, problem.Kind);
        Assert.Equal("urn:leaddiscovery:problem:not-found", problem.Type);
        Assert.False(string.IsNullOrWhiteSpace(problem.TraceId));
    }

    [Fact]
    public async Task Demo_error_state_throws_a_recognisable_exception()
    {
        await Assert.ThrowsAsync<DataSourceUnavailableException>(() => Query(new LeadQuery(DemoState: "error")));
    }

    [Fact]
    public async Task Detail_lookup_is_scoped_to_the_campaign_and_missing_and_foreign_look_alike()
    {
        var source = TestSupport.NewDemoSource();

        Assert.NotNull(await source.GetLeadAsync(DemoIds.FintechCampaign, DemoIds.Lead(1)));

        var foreign = await Assert.ThrowsAsync<ContractProblemException>(() => source.GetLeadAsync(DemoIds.B2BCampaign, DemoIds.Lead(1)));
        var missing = await Assert.ThrowsAsync<ContractProblemException>(() => source.GetLeadAsync(DemoIds.FintechCampaign, DemoIds.Unknown));
        var noCampaign = await Assert.ThrowsAsync<ContractProblemException>(() => source.GetLeadAsync(DemoIds.Unknown, DemoIds.Lead(1)));

        // Başka kampanyanın kaydı ile hiç olmayan kayıt ayırt edilemez (v1 §12.3).
        Assert.All(new[] { foreign, missing, noCampaign }, p => Assert.Equal(ProblemKind.NotFound, p.Kind));
        Assert.Equal(foreign.Message, missing.Message);
    }
}
