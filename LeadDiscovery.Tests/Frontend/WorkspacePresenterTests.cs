using LeadDiscovery.Tests.Frontend.Hosting;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Adapters.Demo;
using LeadDiscovery.Web.ViewModels.Campaigns;
using LeadDiscovery.Web.ViewModels.Icp;

namespace LeadDiscovery.Tests.Frontend;

public class WorkspacePresenterTests
{
    private static (WorkspacePresenter Presenter, TestWorkspaceSource Source, DemoWorkspaceDataSource Demo) NewPresenter()
    {
        var demo = TestSupport.NewDemoSource();
        var source = new TestWorkspaceSource(demo);
        return (new WorkspacePresenter(source), source, demo);
    }

    private static ProductFormViewModel Form(string name = "Test Ürünü", string salesModel = "B2C", bool proposeIcp = true) => new()
    {
        Name = name,
        Description = "Açıklama",
        SalesModel = salesModel,
        Country = "NL",
        TargetIndustries = "E-ticaret",
        UseIcpProposal = proposeIcp
    };

    private static IcpApprovalInput InputFrom(IcpReviewViewModel review) => new()
    {
        ProposalId = review.ProposalId,
        ProposalVersion = review.ProposalVersion,
        Segments = review.Sections.Single(s => s.Definition.Key == "Segments").Value,
        Countries = review.Sections.Single(s => s.Definition.Key == "Countries").Value,
        Industries = review.Sections.Single(s => s.Definition.Key == "Industries").Value,
        NegativeKeywords = review.Sections.Single(s => s.Definition.Key == "NegativeKeywords").Value,
        PlatformSuggestions = review.PlatformOptions.Where(p => p.Selected).Select(p => p.Value).ToList()
    };

    // ---- Kampanya listesi ----

    [Fact]
    public async Task Campaign_list_uses_v1_status_icp_summary_and_the_aggregate_mock_flag()
    {
        var (presenter, _, _) = NewPresenter();

        var list = await presenter.CampaignListAsync();

        Assert.True(list.IsDemo);
        Assert.Equal(2, list.TotalCount);
        var fintech = list.Campaigns.Single(c => c.Id == DemoIds.FintechCampaign);
        Assert.Equal(("ResultsReady", "Sonuçlar hazır"), (fintech.StatusKey, fintech.StatusLabel));
        Assert.Equal("İngiltere", fintech.CountryLabel);            // ISO kodu Türkçe adla gösterilir
        Assert.Equal("Bireysel (B2C)", fintech.SalesModelLabel);
        Assert.Equal("22 Eyl 2026", fintech.CreatedText);
        Assert.True(fintech.ContainsMockData);

        var b2b = list.Campaigns.Single(c => c.Id == DemoIds.B2BCampaign);
        Assert.Equal(("IcpDraft", "ICP onay bekliyor"), (b2b.StatusKey, b2b.StatusLabel));
        Assert.Equal("Almanya", b2b.CountryLabel);
        Assert.Equal(0, b2b.LeadCount);
    }

    [Fact]
    public async Task The_mock_badge_follows_contains_mock_data_not_a_hardcoded_flag()
    {
        var presenter = new WorkspacePresenter(new LiveCampaignSource());

        var list = await presenter.CampaignListAsync();

        Assert.False(list.Campaigns.Single().ContainsMockData);
        Assert.False(list.IsDemo);
    }

    // ---- Ürün ve kampanya oluşturma ----

    [Fact]
    public async Task Creating_a_campaign_runs_product_then_campaign_then_ai_proposal_and_defaults_the_name()
    {
        var (presenter, source, demo) = NewPresenter();

        var result = await presenter.CreateCampaignAsync(Form("PocketWise Plus"));

        Assert.True(result.Succeeded);
        var campaign = await demo.GetCampaignAsync(result.CampaignId!);
        Assert.Equal("PocketWise Plus", campaign.Name);                // kampanya adı boşken ürün adı
        Assert.Equal("Proposed", campaign.IcpStatus);
        Assert.Equal("Ai", (await demo.GetCurrentIcpAsync(campaign.Id)).AsProposal().Mode);
        Assert.Equal("NL", source.LastProductWrite!.Country);
        Assert.Equal(new[] { "E-ticaret" }, source.LastProductWrite.TargetIndustries);
    }

    [Fact]
    public async Task Turning_the_proposal_off_creates_a_manual_empty_icp()
    {
        var (presenter, _, demo) = NewPresenter();

        var result = await presenter.CreateCampaignAsync(Form(proposeIcp: false));
        var review = await presenter.IcpReviewAsync(result.CampaignId!);

        Assert.Equal("Manual", (await demo.GetCurrentIcpAsync(result.CampaignId!)).AsProposal().Mode);
        Assert.True(review!.IsManual);
        Assert.False(review.IsMock);
        Assert.Null(review.ProvenanceText);
        Assert.All(review.Sections, s => Assert.Equal(string.Empty, s.Value));
    }

    [Fact]
    public async Task A_server_side_product_rejection_becomes_form_errors_in_turkish_with_the_trace_id()
    {
        var (presenter, source, _) = NewPresenter();
        source.Faults[nameof(IWorkspaceDataSource.CreateProductAsync)] = new ContractProblemException(
            ProblemKind.Validation,
            new Dictionary<string, string[]> { ["name"] = ["name must be 1..200 characters."], ["currency"] = ["currency is required."] },
            "00-trace");

        var result = await presenter.CreateCampaignAsync(Form());

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Key == "Name" && e.Message.StartsWith("Ürün adı:", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Key == "Currency" && e.Message.StartsWith("Para birimi:", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Key == string.Empty && e.Message == "Başvuru kodu: 00-trace");
        Assert.DoesNotContain(result.Errors, e => e.Message.Contains("must be", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_campaign_name_rejection_is_bound_to_the_campaign_name_field_not_the_product_name()
    {
        var (presenter, source, _) = NewPresenter();
        source.Faults[nameof(IWorkspaceDataSource.CreateCampaignAsync)] = new ContractProblemException(
            ProblemKind.Validation, new Dictionary<string, string[]> { ["name"] = ["name must be 1..200 characters."] });

        var result = await presenter.CreateCampaignAsync(Form());

        Assert.Contains(result.Errors, e => e.Key == "CampaignName" && e.Message.StartsWith("Kampanya adı:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Updating_the_product_uses_the_products_own_id_and_unknown_campaigns_give_null()
    {
        var (presenter, _, demo) = NewPresenter();
        var form = Form("PayBridge v2", "B2B");

        var result = await presenter.UpdateProductAsync(DemoIds.B2BCampaign, form);
        var missing = await presenter.UpdateProductAsync(DemoIds.Unknown, form);

        Assert.True(result!.Succeeded);
        Assert.Equal("PayBridge v2", (await demo.GetProductAsync(DemoIds.B2BProduct)).Name);
        Assert.Null(missing);
    }

    [Fact]
    public async Task Product_form_is_prefilled_from_the_product_resource_and_unknown_campaign_gives_null()
    {
        var (presenter, _, _) = NewPresenter();

        var form = await presenter.ProductFormAsync(DemoIds.FintechCampaign);

        Assert.True(form!.IsEdit);
        Assert.Equal("GB", form.Country);
        Assert.Equal("GBP", form.Currency);
        Assert.Equal("Kişisel finans\nDijital bankacılık", form.TargetIndustries);
        Assert.Null(await presenter.ProductFormAsync(DemoIds.Unknown));
        Assert.Equal("Kart ve bütçe uygulaması — İngiltere", await presenter.CampaignNameAsync(DemoIds.FintechCampaign));
    }

    // ---- ICP inceleme ----

    [Fact]
    public async Task Approved_fintech_icp_marks_the_users_addition_against_the_original_proposal()
    {
        var (presenter, _, _) = NewPresenter();

        var review = (await presenter.IcpReviewAsync(DemoIds.FintechCampaign))!;

        Assert.True(review.IsApproved);
        Assert.Equal(2, review.Revision);
        Assert.Equal(1, review.AddedCount);                         // "reklam" önerilmemişti
        Assert.Equal(0, review.RemovedCount);
        var negative = review.Sections.Single(s => s.Definition.Key == "NegativeKeywords");
        Assert.Contains("reklam", negative.Value);
        Assert.DoesNotContain("reklam", negative.Suggested);        // önerilen değerler özgün öneriden gelir
        Assert.Equal(10, review.Sections.Count);
        Assert.Equal("deterministic-mock · mock-icp-v1 · icp-v1", review.ProvenanceText);
        Assert.True(review.IsMock);
        Assert.False(review.ProposalChanged);
    }

    [Fact]
    public async Task The_review_carries_the_opaque_proposal_id_and_version_unchanged()
    {
        var (presenter, _, demo) = NewPresenter();

        var review = (await presenter.IcpReviewAsync(DemoIds.B2BCampaign))!;
        var current = (await demo.GetCurrentIcpAsync(DemoIds.B2BCampaign)).AsProposal();

        Assert.Equal(current.ProposalId, review.ProposalId);
        Assert.Equal(current.ProposalVersion, review.ProposalVersion);
        Assert.False(review.IsApproved);
        Assert.Contains(review.PlatformOptions, p => p is { Value: "LinkedIn", Selected: true, Suggested: true });
        Assert.DoesNotContain(review.PlatformOptions, p => p.Value == "Mock");      // Mock yalnızca önerilmişse görünür
        Assert.DoesNotContain(review.InputHints, h => h.Contains("Hedef sektör", StringComparison.Ordinal));   // ürünün hedef sektörleri var
    }

    [Fact]
    public async Task Unknown_campaign_or_a_campaign_without_icp_give_null_never_an_exception()
    {
        var (presenter, _, demo) = NewPresenter();
        var product = await demo.CreateProductAsync(Form().ToWriteDto());
        var empty = await demo.CreateCampaignAsync(new CampaignCreateDto(product.Id, "Önerisiz", null));

        Assert.Null(await presenter.IcpReviewAsync(DemoIds.Unknown));
        Assert.Null(await presenter.IcpReviewAsync(empty.Id));
    }

    // ---- ICP onayı ----

    [Fact]
    public async Task Approving_sends_proposal_id_opaque_version_and_the_full_eleven_array_profile_without_user_edits()
    {
        var (presenter, source, _) = NewPresenter();
        var review = (await presenter.IcpReviewAsync(DemoIds.B2BCampaign))!;
        var input = InputFrom(review);
        input.NegativeKeywords += "\nkripto";

        var result = (await presenter.ApproveIcpAsync(DemoIds.B2BCampaign, input))!;

        Assert.Equal(IcpApprovalOutcome.Approved, result.Outcome);
        Assert.Equal(2, result.Revision);
        var request = source.LastApproval!;
        Assert.Equal(review.ProposalId, request.ProposalId);
        Assert.Equal(review.ProposalVersion, request.ProposalVersion);
        Assert.Contains("kripto", request.Profile.NegativeKeywords);
        Assert.Equal(11, typeof(IcpProfileDto).GetProperties().Count(p => p.GetValue(request.Profile) is IReadOnlyList<string>));
        Assert.Null(typeof(ApproveIcpRequestDto).GetProperty("UserEdits"));
    }

    [Fact]
    public async Task A_409_conflict_keeps_the_users_edits_and_refreshes_the_opaque_version()
    {
        var (presenter, _, demo) = NewPresenter();
        var review = (await presenter.IcpReviewAsync(DemoIds.B2BCampaign))!;
        var input = InputFrom(review);
        input.Industries = "Kendi sektörüm";
        demo.SimulateProposalChange(DemoIds.B2BCampaign);          // başka biri öneriyi değiştirdi

        var result = (await presenter.ApproveIcpAsync(DemoIds.B2BCampaign, input))!;

        Assert.Equal(IcpApprovalOutcome.Conflict, result.Outcome);
        var refreshed = result.Review!;
        Assert.True(refreshed.ProposalChanged);
        Assert.Equal("Kendi sektörüm", refreshed.Sections.Single(s => s.Definition.Key == "Industries").Value);   // düzenleme korundu
        Assert.NotEqual(review.ProposalVersion, refreshed.ProposalVersion);
        Assert.Equal((await demo.GetCurrentIcpAsync(DemoIds.B2BCampaign)).AsProposal().ProposalVersion, refreshed.ProposalVersion);
        Assert.Equal("Proposed", (await demo.GetCampaignAsync(DemoIds.B2BCampaign)).IcpStatus);      // hiçbir şey onaylanmadı

        // Yenilenen sürümle yeniden gönderince onay geçer ve kullanıcının düzenlemesi korunur.
        var retry = InputFrom(refreshed);
        retry.Industries = "Kendi sektörüm";
        Assert.Equal(IcpApprovalOutcome.Approved, (await presenter.ApproveIcpAsync(DemoIds.B2BCampaign, retry))!.Outcome);
    }

    [Fact]
    public async Task A_stale_posted_version_is_flagged_on_any_re_render_not_only_after_a_409()
    {
        var (presenter, _, demo) = NewPresenter();
        var review = (await presenter.IcpReviewAsync(DemoIds.B2BCampaign))!;
        var input = InputFrom(review);
        input.Industries = "Yarım kalan düzenleme";
        demo.SimulateProposalChange(DemoIds.B2BCampaign);

        // İstemci tarafı doğrulama başarısız olup form yeniden gösterilirken öneri değişmişse kullanıcı uyarılır.
        var refreshed = (await presenter.IcpReviewAsync(DemoIds.B2BCampaign, input))!;

        Assert.True(refreshed.ProposalChanged);
        Assert.NotEqual(review.ProposalVersion, refreshed.ProposalVersion);
        Assert.Equal("Yarım kalan düzenleme", refreshed.Sections.Single(s => s.Definition.Key == "Industries").Value);
        Assert.False((await presenter.IcpReviewAsync(DemoIds.B2BCampaign))!.ProposalChanged);       // düzenleme yoksa uyarı da yok
    }

    [Fact]
    public async Task A_400_rejection_binds_errors_to_the_form_and_keeps_the_edits()
    {
        var (presenter, source, _) = NewPresenter();
        var review = (await presenter.IcpReviewAsync(DemoIds.B2BCampaign))!;
        var input = InputFrom(review);
        input.NegativeKeywords = "kendi kelimem";
        source.Faults[nameof(IWorkspaceDataSource.ApproveIcpAsync)] = new ContractProblemException(
            ProblemKind.Validation,
            new Dictionary<string, string[]>
            {
                ["profile.negativeKeywords"] = ["profile.negativeKeywords is required; use an empty array for an intentional empty value."],
                ["proposalVersion"] = ["proposalVersion is required."],
                ["profile.unknownThing"] = ["profile.unknownThing is not accepted."]
            },
            "00-abc");

        var result = (await presenter.ApproveIcpAsync(DemoIds.B2BCampaign, input))!;

        Assert.Equal(IcpApprovalOutcome.Invalid, result.Outcome);
        Assert.Contains(result.Errors!, e => e.Key == "NegativeKeywords" && e.Message.StartsWith("Negatif anahtar kelimeler:", StringComparison.Ordinal));
        Assert.Contains(result.Errors!, e => e.Key == "ProposalVersion" && e.Message.Contains("Sayfayı yenileyip", StringComparison.Ordinal));
        Assert.Contains(result.Errors!, e => e.Key == string.Empty && e.Message == ContractErrors.UnknownFieldMessage);     // bilinmeyen yol model düzeyine düşer
        Assert.Contains(result.Errors!, e => e.Message == "Başvuru kodu: 00-abc");
        Assert.DoesNotContain(result.Errors!, e => e.Message.Contains("required", StringComparison.Ordinal));          // İngilizce sunucu metni gösterilmez
        Assert.Equal("kendi kelimem", result.Review!.Sections.Single(s => s.Definition.Key == "NegativeKeywords").Value);
    }

    [Fact]
    public async Task Approving_for_an_unknown_campaign_gives_null()
    {
        var (presenter, _, _) = NewPresenter();

        Assert.Null(await presenter.ApproveIcpAsync(DemoIds.Unknown, new IcpApprovalInput { ProposalId = DemoIds.B2BProposal, ProposalVersion = "pv_x", Segments = "a" }));
    }

    // ---- 401 / 403 / 404 ----

    [Fact]
    public async Task Unauthorized_and_forbidden_problems_propagate_so_the_filter_can_redirect()
    {
        var (presenter, source, _) = NewPresenter();

        source.Faults[nameof(IWorkspaceDataSource.GetCampaignsAsync)] = new ContractProblemException(ProblemKind.Unauthorized);
        Assert.Equal(ProblemKind.Unauthorized, (await Assert.ThrowsAsync<ContractProblemException>(() => presenter.CampaignListAsync())).Kind);

        source.Faults[nameof(IWorkspaceDataSource.GetCampaignAsync)] = new ContractProblemException(ProblemKind.Forbidden);
        Assert.Equal(ProblemKind.Forbidden, (await Assert.ThrowsAsync<ContractProblemException>(() => presenter.IcpReviewAsync(DemoIds.B2BCampaign))).Kind);
        Assert.Equal(ProblemKind.Forbidden, (await Assert.ThrowsAsync<ContractProblemException>(() => presenter.ProductFormAsync(DemoIds.B2BCampaign))).Kind);
    }

    [Fact]
    public async Task A_missing_or_foreign_campaign_is_null_even_when_the_source_throws_the_404_synchronously()
    {
        var presenter = new WorkspacePresenter(TestSupport.NewDemoSource());     // Demo kaynağı 404'ü senkron fırlatır

        Assert.Null(await presenter.IcpReviewAsync(DemoIds.Unknown));
        Assert.Null(await presenter.ProductFormAsync(DemoIds.Unknown));
        Assert.Null(await presenter.CampaignNameAsync(DemoIds.Unknown));
    }

    [Fact]
    public void Input_hints_are_local_rules_that_list_only_missing_things()
    {
        var bare = new ProductDto(DemoIds.B2BProduct, "A", "B", null, null, null, null, null, null, "B2C", [], null, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);
        var full = bare with { SolvedProblem = "x", Country = "GB", MinPrice = 1m, MaxPrice = 2m, Currency = "GBP", TargetIndustries = ["SaaS"] };

        Assert.Equal(4, WorkspaceMapper.InputHints(bare).Count);
        Assert.Empty(WorkspaceMapper.InputHints(full));
    }

    /// <summary>Gerçek (DEMO olmayan) kaynağı taklit eder: kampanyada sahte/mock veri yoktur.</summary>
    private sealed class LiveCampaignSource : IWorkspaceDataSource
    {
        private static readonly CampaignSummaryDto Campaign = new(
            DemoIds.FintechCampaign, "Gerçek kampanya", null, "Active",
            new ProductSummaryDto(DemoIds.FintechProduct, "Ürün", "B2B", "DE"), "Approved", 3, false,
            DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

        public bool IsDemo => false;

        public Task<PageDto<CampaignSummaryDto>> GetCampaignsAsync(int page = 1, int pageSize = 100, CancellationToken ct = default) =>
            Task.FromResult(new PageDto<CampaignSummaryDto>([Campaign], page, pageSize, 1));

        public Task<CampaignSummaryDto> GetCampaignAsync(string campaignId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ProductDto> GetProductAsync(string productId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ProductDto> CreateProductAsync(ProductWriteDto product, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ProductDto> UpdateProductAsync(string productId, ProductWriteDto product, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CampaignSummaryDto> CreateCampaignAsync(CampaignCreateDto request, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IcpProposalDto> ProposeIcpAsync(string campaignId, IcpProposeRequestDto request, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CurrentIcpDto> GetCurrentIcpAsync(string campaignId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IcpProposalDto> GetIcpProposalAsync(string campaignId, string proposalId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ApprovedIcpDto> ApproveIcpAsync(string campaignId, ApproveIcpRequestDto request, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<LeadPageDto> GetLeadsAsync(string campaignId, LeadQuery query, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<ResearchJobDto> StartResearchAsync(string campaignId, ResearchStartRequestDto request, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<ResearchJobDto> GetResearchJobAsync(string campaignId, string jobId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<LeadDetailDto> GetLeadAsync(string campaignId, string leadId, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
