using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Common;

namespace LeadDiscovery.Tests.Frontend;

public class DemoFixtureIntegrityTests
{
    private static async Task<List<LeadDetailDto>> AllLeads()
    {
        var source = TestSupport.NewDemoSource();
        var page = await source.GetLeadsAsync("cmp-demo-fintech", new LeadQuery(PageSize: 100));
        var details = new List<LeadDetailDto>();
        foreach (var item in page.Items)
            details.Add((await source.GetLeadAsync("cmp-demo-fintech", item.Id))!);
        return details;
    }

    [Fact]
    public async Task Fixture_loads_twelve_leads_across_all_five_categories()
    {
        var leads = await AllLeads();

        Assert.Equal(12, leads.Count);
        Assert.Equal(5, leads.Select(l => l.Score.Category).Distinct().Count());
    }

    [Fact]
    public async Task Every_demo_record_is_marked_as_mock()
    {
        var leads = await AllLeads();

        Assert.All(leads, l =>
        {
            Assert.True(l.Candidate.IsMock, $"{l.Id} aday IsMock değil");
            Assert.True(l.Analysis.IsMock, $"{l.Id} analiz IsMock değil");
            Assert.Null(l.Candidate.SourceUrl);     // gerçek bağlantı uydurulmaz
        });

        var source = TestSupport.NewDemoSource();
        Assert.All(await source.GetCampaignsAsync(), c => Assert.True(c.IsMock));
        Assert.True((await source.GetIcpProposalAsync("cmp-demo-fintech"))!.IsMock);
    }

    [Fact]
    public async Task Categories_match_the_documented_score_bands()
    {
        // Ortak prompt, Aşama 6: 81–100 Sıcak, 61–80 Ilık, 41–60 Potansiyel, 21–40 Soğuk, 0–20 Hedef dışı.
        static string Expected(int score) => score switch
        {
            >= 81 => "Hot",
            >= 61 => "Warm",
            >= 41 => "Potential",
            >= 21 => "Cold",
            _ => "OutOfScope"
        };

        foreach (var lead in await AllLeads())
            Assert.Equal(Expected(lead.Score.TotalScore), lead.Score.Category);
    }

    [Fact]
    public async Task Breakdown_adds_up_to_the_total_and_respects_maximums()
    {
        foreach (var lead in await AllLeads())
        {
            Assert.Equal(lead.Score.TotalScore, lead.Score.Breakdown.Sum(b => b.Score));
            Assert.All(lead.Score.Breakdown, b => Assert.InRange(b.Score, 0, b.MaxScore));
            Assert.Equal(100, lead.Score.Breakdown.Sum(b => b.MaxScore));   // B2C ağırlıkları 35+20+20+15+10
            Assert.InRange(lead.Score.TotalScore, 0, 100);
            Assert.InRange(lead.Score.Confidence, 0, 100);
        }
    }

    [Fact]
    public async Task Identifiers_are_unique_and_consistent()
    {
        var leads = await AllLeads();

        Assert.Equal(leads.Count, leads.Select(l => l.Id).Distinct().Count());
        Assert.All(leads, l =>
        {
            Assert.Equal(l.Id, l.Analysis.LeadId);
            Assert.Equal(l.Id, l.Score.LeadId);
            Assert.Equal("cmp-demo-fintech", l.Candidate.CampaignId);
        });
    }

    [Fact]
    public async Task Leads_needing_review_explain_why()
    {
        var reviews = (await AllLeads()).Where(l => l.ReviewRequired).ToList();

        Assert.NotEmpty(reviews);
        Assert.All(reviews, l => Assert.False(string.IsNullOrWhiteSpace(l.ReviewReason)));
    }

    [Fact]
    public async Task Approved_icp_fixture_is_consistent_with_its_proposal()
    {
        var source = TestSupport.NewDemoSource();
        var proposal = (await source.GetIcpProposalAsync("cmp-demo-fintech"))!;
        var approved = (await source.GetApprovedIcpAsync("cmp-demo-fintech"))!;

        Assert.Equal(proposal.Id, approved.ProposalId);
        // Onaylı negatif anahtar kelimeler = öneri + kullanıcının eklediği "reklam".
        Assert.Contains("reklam", approved.ActiveFilters.NegativeKeywords);
        Assert.Contains("reklam", approved.UserEdits.Added.NegativeKeywords);
        Assert.Empty(approved.UserEdits.Removed.NegativeKeywords);
    }
}

public class DemoLeadQueryTests
{
    private static Task<LeadPageDto> Query(LeadQuery q) => TestSupport.NewDemoSource().GetLeadsAsync("cmp-demo-fintech", q);

    private static int[] Scores(LeadPageDto page) => page.Items.Select(i => i.Score.TotalScore).ToArray();

    [Fact]
    public async Task Default_order_is_highest_score_first_with_ten_per_page()
    {
        var page = await Query(new LeadQuery());

        Assert.Equal(12, page.TotalCount);
        Assert.Equal(10, page.Items.Count);
        Assert.Equal(new[] { 92, 87, 84, 78, 69, 66, 54, 47, 38, 33 }, Scores(page));
    }

    [Fact]
    public async Task Second_page_holds_the_rest_and_out_of_range_pages_are_clamped()
    {
        var second = await Query(new LeadQuery(Page: 2));
        var beyond = await Query(new LeadQuery(Page: 99));
        var negative = await Query(new LeadQuery(Page: -4));

        Assert.Equal(new[] { 24, 12 }, Scores(second));
        Assert.Equal(2, beyond.Page);
        Assert.Equal(1, negative.Page);
    }

    [Fact]
    public async Task Ascending_score_and_other_sorts()
    {
        Assert.Equal(new[] { 12, 24, 33 }, Scores(await Query(new LeadQuery(Sort: "score_asc", PageSize: 3))));

        var byName = (await Query(new LeadQuery(Sort: "name_asc", PageSize: 100))).Items.Select(i => i.Candidate.DisplayName).ToList();
        Assert.Equal(byName.OrderBy(n => n, StringComparer.OrdinalIgnoreCase), byName);

        var byDate = (await Query(new LeadQuery(Sort: "date_desc", PageSize: 100))).Items.Select(i => i.Candidate.CollectedAt).ToList();
        Assert.Equal(byDate.OrderByDescending(d => d), byDate);

        Assert.Equal(92, Scores(await Query(new LeadQuery(Sort: "does-not-exist")))[0]);
    }

    [Theory]
    [InlineData(60, 100, new[] { 92, 87, 84, 78, 69, 66 })]
    [InlineData(40, 60, new[] { 54, 47 })]
    [InlineData(0, 20, new[] { 12 })]
    [InlineData(92, 92, new[] { 92 })]
    public async Task Score_range_is_inclusive(int min, int max, int[] expected)
    {
        Assert.Equal(expected, Scores(await Query(new LeadQuery(MinScore: min, MaxScore: max))));
    }

    [Fact]
    public async Task Category_filter_combines_with_or_inside_the_group()
    {
        var page = await Query(new LeadQuery(Categories: new[] { "Hot", "OutOfScope" }));

        Assert.Equal(new[] { 92, 87, 84, 12 }, Scores(page));
    }

    [Fact]
    public async Task Different_filter_groups_combine_with_and()
    {
        var page = await Query(new LeadQuery(
            Categories: new[] { "Hot", "Warm" },
            Platforms: new[] { "Reddit (örnek)" },
            Locations: new[] { "Londra" }));

        Assert.All(page.Items, i =>
        {
            Assert.Equal("Reddit (örnek)", i.Candidate.SourceType);
            Assert.Equal("Londra", i.Candidate.Location);
            Assert.Contains(i.Score.Category, new[] { "Hot", "Warm" });
        });
        Assert.Equal(new[] { 92, 78 }, Scores(page));
    }

    [Fact]
    public async Task Industry_and_location_filters()
    {
        Assert.Equal(new[] { 87, 54, 24 }, Scores(await Query(new LeadQuery(Industries: new[] { "Bütçe uygulaması" }))));
        Assert.Equal(new[] { 38 }, Scores(await Query(new LeadQuery(Locations: new[] { "Belfast" }))));
    }

    [Fact]
    public async Task Leads_without_location_never_match_a_location_filter()
    {
        var page = await Query(new LeadQuery(Locations: new[] { "Londra", "Manchester", "Edinburgh", "Leeds", "Belfast", "Bristol" }, PageSize: 100));

        Assert.All(page.Items, i => Assert.NotNull(i.Candidate.Location));
        Assert.Equal(10, page.TotalCount);      // konumu olmayan 2 aday (lead-008, lead-010) hariç
    }

    [Theory]
    [InlineData("döviz", 1)]
    [InlineData("DÖVİZ", 1)]            // büyük/küçük harf duyarsız (Türkçe karakterler dahil)
    [InlineData("bütçe", 2)]
    [InlineData("demo_gezgin", 1)]      // aday adı
    [InlineData("r/demo_ukpara", 4)]    // kaynak bağlamı
    [InlineData("zzzz", 0)]
    public async Task Text_search(string text, int expectedCount)
    {
        var page = await Query(new LeadQuery(Text: text, PageSize: 100));
        Assert.Equal(expectedCount, page.TotalCount);
    }

    [Fact]
    public async Task Review_only_filter()
    {
        var page = await Query(new LeadQuery(ReviewRequiredOnly: true));

        Assert.Equal(2, page.TotalCount);
        Assert.All(page.Items, i => Assert.True(i.ReviewRequired));
    }

    [Fact]
    public async Task Facets_list_distinct_sorted_values_from_the_whole_campaign_not_just_the_filtered_page()
    {
        var page = await Query(new LeadQuery(Categories: new[] { "OutOfScope" }));

        Assert.Equal(1, page.TotalCount);
        Assert.Equal(new[] { "Forum (örnek)", "Reddit (örnek)" }, page.Facets.Platforms);
        Assert.Contains("Seyahat kartı", page.Facets.Industries);
        Assert.Equal(page.Facets.Locations.Order(StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: true)), page.Facets.Locations);
        Assert.DoesNotContain(page.Facets.Locations, string.IsNullOrEmpty);
    }

    [Fact]
    public async Task Unknown_campaign_returns_an_empty_page()
    {
        var page = await TestSupport.NewDemoSource().GetLeadsAsync("nope", new LeadQuery());

        Assert.Equal(0, page.TotalCount);
        Assert.Empty(page.Items);
        Assert.Empty(page.Facets.Platforms);
    }

    [Fact]
    public async Task Demo_error_state_throws_a_recognisable_exception()
    {
        await Assert.ThrowsAsync<DataSourceUnavailableException>(() => Query(new LeadQuery(DemoState: "error")));
    }

    [Fact]
    public async Task Detail_lookup_is_scoped_to_the_campaign()
    {
        var source = TestSupport.NewDemoSource();

        Assert.NotNull(await source.GetLeadAsync("cmp-demo-fintech", "lead-001"));
        Assert.Null(await source.GetLeadAsync("cmp-demo-b2b", "lead-001"));
        Assert.Null(await source.GetLeadAsync("cmp-demo-fintech", "lead-999"));
    }
}

public class DemoCampaignLifecycleTests
{
    private static ProductInputDto Product(string salesModel = "B2C", string? country = "Hollanda", IReadOnlyList<string>? industries = null) =>
        new(null, "Yeni Ürün", "Açıklama", null, country, null, null, null, null, salesModel, null, industries ?? new[] { "E-ticaret" });

    [Fact]
    public async Task Created_campaign_starts_as_draft_and_is_listed_first()
    {
        var source = TestSupport.NewDemoSource();

        var campaign = await source.CreateCampaignAsync(Product(), proposeIcp: true);
        var list = await source.GetCampaignsAsync();

        Assert.Equal("IcpDraft", campaign.Status);
        Assert.True(campaign.IsMock);
        Assert.Equal(0, campaign.LeadCount);
        Assert.Equal(campaign.Id, list[0].Id);       // en yeni önce
        Assert.Equal(3, list.Count);
    }

    [Fact]
    public async Task Proposed_icp_is_labelled_as_a_mock_template_and_reflects_user_input_only()
    {
        var source = TestSupport.NewDemoSource();
        var campaign = await source.CreateCampaignAsync(Product("B2B", "Hollanda", new[] { "E-ticaret", "SaaS" }), proposeIcp: true);

        var proposal = (await source.GetIcpProposalAsync(campaign.Id))!;

        Assert.True(proposal.IsMock);
        Assert.StartsWith("ÖRNEK (mock)", proposal.ReasoningSummary);
        Assert.Equal(new[] { "Hollanda" }, proposal.Countries);
        Assert.Equal(new[] { "E-ticaret", "SaaS" }, proposal.Industries);
        Assert.NotEmpty(proposal.JobTitles);          // B2B için karar verici unvanlar
        Assert.NotEmpty(proposal.CompanySizes);
    }

    [Fact]
    public async Task B2C_template_leaves_company_size_and_job_titles_empty()
    {
        var source = TestSupport.NewDemoSource();
        var campaign = await source.CreateCampaignAsync(Product("B2C"), proposeIcp: true);

        var proposal = (await source.GetIcpProposalAsync(campaign.Id))!;

        Assert.Empty(proposal.JobTitles);
        Assert.Empty(proposal.CompanySizes);
    }

    [Fact]
    public async Task Manual_icp_is_empty_and_not_marked_as_mock_ai_output()
    {
        var source = TestSupport.NewDemoSource();
        var campaign = await source.CreateCampaignAsync(Product(), proposeIcp: false);

        var proposal = (await source.GetIcpProposalAsync(campaign.Id))!;

        Assert.False(proposal.IsMock);
        Assert.Equal(0, proposal.Version);
        Assert.Empty(proposal.Industries);
        Assert.Empty(proposal.PositiveKeywords);
    }

    [Fact]
    public async Task Approving_records_edits_bumps_revision_and_moves_status()
    {
        var source = TestSupport.NewDemoSource();
        var campaign = await source.CreateCampaignAsync(Product(), proposeIcp: true);
        var proposal = (await source.GetIcpProposalAsync(campaign.Id))!;

        var criteria = WorkspaceMapper.Criteria(proposal) with
        {
            Industries = new[] { "SaaS" },                 // E-ticaret kaldırıldı, SaaS eklendi
            NegativeKeywords = proposal.NegativeKeywords.Append("kripto").ToList()
        };

        var first = await source.ApproveIcpAsync(campaign.Id, new ApproveIcpRequestDto(proposal.Id, criteria));
        var second = await source.ApproveIcpAsync(campaign.Id, new ApproveIcpRequestDto(proposal.Id, criteria));

        Assert.Equal(1, first.Revision);
        Assert.Equal(2, second.Revision);
        Assert.Equal(new[] { "SaaS" }, first.UserEdits.Added.Industries);
        Assert.Equal(new[] { "E-ticaret" }, first.UserEdits.Removed.Industries);
        Assert.Equal(new[] { "kripto" }, first.UserEdits.Added.NegativeKeywords);
        Assert.Equal("IcpApproved", (await source.GetCampaignAsync(campaign.Id))!.Status);
        Assert.Equal(new DateTimeOffset(2026, 9, 30, 12, 0, 0, TimeSpan.Zero), first.ApprovedAt);
    }

    [Fact]
    public async Task Approving_does_not_downgrade_a_campaign_that_already_has_results()
    {
        var source = TestSupport.NewDemoSource();
        var proposal = (await source.GetIcpProposalAsync("cmp-demo-fintech"))!;

        await source.ApproveIcpAsync("cmp-demo-fintech", new ApproveIcpRequestDto(proposal.Id, WorkspaceMapper.Criteria(proposal)));

        Assert.Equal("ResultsReady", (await source.GetCampaignAsync("cmp-demo-fintech"))!.Status);
    }

    [Fact]
    public async Task Approving_with_a_wrong_proposal_id_is_rejected()
    {
        var source = TestSupport.NewDemoSource();
        var proposal = (await source.GetIcpProposalAsync("cmp-demo-fintech"))!;

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            source.ApproveIcpAsync("cmp-demo-fintech", new ApproveIcpRequestDto("icp-yok", WorkspaceMapper.Criteria(proposal))));
    }

    [Fact]
    public async Task Updating_the_product_updates_the_campaign_summary_but_keeps_the_id()
    {
        var source = TestSupport.NewDemoSource();
        var product = (await source.GetProductAsync("cmp-demo-b2b"))!;

        await source.UpdateProductAsync("cmp-demo-b2b", product with { Name = "PayBridge v2", Country = "Fransa" });

        var campaign = (await source.GetCampaignAsync("cmp-demo-b2b"))!;
        Assert.Equal("PayBridge v2", campaign.ProductName);
        Assert.Equal("Fransa", campaign.Country);
        Assert.Equal(product.Id, (await source.GetProductAsync("cmp-demo-b2b"))!.Id);
    }

    [Fact]
    public async Task Updating_an_unknown_campaign_fails()
    {
        var source = TestSupport.NewDemoSource();
        await Assert.ThrowsAsync<KeyNotFoundException>(() => source.UpdateProductAsync("nope", Product()));
    }

    [Fact]
    public async Task Each_source_instance_is_isolated()
    {
        var a = TestSupport.NewDemoSource();
        var b = TestSupport.NewDemoSource();

        await a.CreateCampaignAsync(Product(), true);

        Assert.Equal(3, (await a.GetCampaignsAsync()).Count);
        Assert.Equal(2, (await b.GetCampaignsAsync()).Count);
    }
}
