using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Adapters.Demo;

namespace LeadDiscovery.Tests.Frontend;

/// <summary>Ürün → kampanya → ICP önerisi → onay yaşam döngüsü ve sunucu davranışları (v1 §4–§6, §12).</summary>
public class DemoCampaignLifecycleTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);

    private static ProductWriteDto Product(string salesModel = "B2C", string? country = "NL", IReadOnlyList<string>? industries = null) =>
        new("Yeni Ürün", "Açıklama", null, country, null, null, null, null, salesModel, industries ?? ["E-ticaret"], null);

    private static async Task<(DemoWorkspaceDataSource Source, CampaignSummaryDto Campaign)> NewCampaign(string mode = "Ai", ProductWriteDto? product = null)
    {
        var source = TestSupport.NewDemoSource();
        var created = await source.CreateProductAsync(product ?? Product());
        var campaign = await source.CreateCampaignAsync(new CampaignCreateDto(created.Id, "Yeni kampanya", null));
        await source.ProposeIcpAsync(campaign.Id, new IcpProposeRequestDto(mode, null));
        return (source, campaign);
    }

    private static async Task<ContractProblemException> Problem(Func<Task> act) => await Assert.ThrowsAsync<ContractProblemException>(act);

    [Fact]
    public async Task A_new_campaign_starts_as_a_draft_without_icp_or_mock_data_and_is_listed_first()
    {
        var source = TestSupport.NewDemoSource();
        var product = await source.CreateProductAsync(Product());

        var campaign = await source.CreateCampaignAsync(new CampaignCreateDto(product.Id, "  Yeni kampanya  ", "Not"));
        var list = await source.GetCampaignsAsync();

        Assert.Equal("Draft", campaign.Status);
        Assert.Equal("None", campaign.IcpStatus);
        Assert.Equal(0, campaign.LeadCount);
        Assert.False(campaign.ContainsMockData);          // henüz sağlayıcı/araştırma çıktısı yok
        Assert.Equal("Yeni kampanya", campaign.Name);     // kırpılır
        Assert.Equal(Now, campaign.CreatedAt);
        Assert.Equal(campaign.Id, list.Items[0].Id);       // en yeni önce
        Assert.Equal(3, list.TotalCount);
    }

    [Fact]
    public async Task Proposing_with_ai_gives_a_mock_template_that_reflects_user_input_only()
    {
        var (source, campaign) = await NewCampaign("Ai", Product("B2B", "NL", ["E-ticaret", "SaaS"]));

        var current = await source.GetCurrentIcpAsync(campaign.Id);
        var proposal = current.AsProposal();

        Assert.True(proposal.IsMock);
        Assert.Equal("Ai", proposal.Mode);
        Assert.Equal("Proposed", proposal.Status);
        Assert.Equal(("deterministic-mock", "mock-icp-v1", "icp-v1"), (proposal.Provider, proposal.Model, proposal.PromptVersion));
        Assert.StartsWith("ÖRNEK (mock)", proposal.ReasoningSummary);
        Assert.Equal(new[] { "NL" }, proposal.Profile.Countries);
        Assert.Equal(new[] { "E-ticaret", "SaaS" }, proposal.Profile.Industries);
        Assert.NotEmpty(proposal.Profile.JobTitles);          // B2B için karar verici unvanlar
        Assert.NotEmpty(proposal.Profile.CompanySizes);
        Assert.NotEmpty(proposal.Profile.NeedSignals);
        Assert.False(string.IsNullOrWhiteSpace(proposal.ProposalVersion));
        Assert.Null(current.AsApproved());

        var summary = await source.GetCampaignAsync(campaign.Id);
        Assert.Equal("Proposed", summary.IcpStatus);
        Assert.True(summary.ContainsMockData);
    }

    [Fact]
    public async Task B2C_template_leaves_company_size_and_job_titles_empty_but_keeps_every_array()
    {
        var (source, campaign) = await NewCampaign("Ai", Product("B2C"));

        var profile = (await source.GetCurrentIcpAsync(campaign.Id)).AsProposal().Profile;

        Assert.Empty(profile.JobTitles);
        Assert.Empty(profile.CompanySizes);
        Assert.All(AllArrays(profile), array => Assert.NotNull(array));       // on bir dizinin tamamı mevcut
    }

    [Fact]
    public async Task Manual_proposal_is_an_empty_versioned_profile_without_a_provider_and_is_not_mock()
    {
        var (source, campaign) = await NewCampaign("Manual");

        var proposal = (await source.GetCurrentIcpAsync(campaign.Id)).AsProposal();

        Assert.Equal("Manual", proposal.Mode);
        Assert.False(proposal.IsMock);
        Assert.Null(proposal.Provider);
        Assert.Null(proposal.Model);
        Assert.Null(proposal.PromptVersion);
        Assert.False(string.IsNullOrWhiteSpace(proposal.ProposalVersion));
        Assert.Equal(11, AllArrays(proposal.Profile).Count());
        Assert.All(AllArrays(proposal.Profile), array => Assert.Empty(array));
        Assert.False((await source.GetCampaignAsync(campaign.Id)).ContainsMockData);
    }

    [Fact]
    public async Task Approving_returns_the_full_profile_with_a_new_profile_version_and_keeps_the_original_proposal_immutable()
    {
        var (source, campaign) = await NewCampaign("Ai");
        var proposal = (await source.GetCurrentIcpAsync(campaign.Id)).AsProposal();
        var profile = proposal.Profile with { Industries = ["SaaS"], NegativeKeywords = [.. proposal.Profile.NegativeKeywords, "kripto"] };

        var first = await source.ApproveIcpAsync(campaign.Id, new ApproveIcpRequestDto(proposal.ProposalId, proposal.ProposalVersion, profile));
        var second = await source.ApproveIcpAsync(campaign.Id, new ApproveIcpRequestDto(proposal.ProposalId, proposal.ProposalVersion, profile));
        var original = await source.GetIcpProposalAsync(campaign.Id, proposal.ProposalId);

        Assert.Equal(proposal.Revision + 1, first.Revision);
        Assert.Equal(first.Revision + 1, second.Revision);
        Assert.Equal("Approved", first.Status);
        Assert.Equal(profile, first.Profile);
        Assert.Equal(proposal.ProposalVersion, first.ProposalVersion);
        Assert.NotEqual(first.ProfileVersion, second.ProfileVersion);
        Assert.Equal(Now, first.ApprovedAt);
        Assert.True(first.IsMock);
        Assert.Equal(new[] { "E-ticaret" }, original.Profile.Industries);   // özgün öneri değişmez (karşılaştırma için)
        Assert.Equal("Approved", (await source.GetCampaignAsync(campaign.Id)).IcpStatus);
        Assert.Equal("Draft", (await source.GetCampaignAsync(campaign.Id)).Status);   // yaşam döngüsü durumu onayla değişmez
    }

    [Fact]
    public async Task Approving_does_not_touch_an_active_campaign_with_results()
    {
        var source = TestSupport.NewDemoSource();
        var current = await source.GetCurrentIcpAsync(DemoIds.FintechCampaign);

        await source.ApproveIcpAsync(DemoIds.FintechCampaign,
            new ApproveIcpRequestDto(current.AsProposal().ProposalId, current.AsProposal().ProposalVersion, current.AsProposal().Profile));

        var summary = await source.GetCampaignAsync(DemoIds.FintechCampaign);
        Assert.Equal("Active", summary.Status);
        Assert.Equal(12, summary.LeadCount);
    }

    [Fact]
    public async Task A_stale_proposal_version_is_a_409_conflict_that_does_not_reveal_the_current_version()
    {
        var (source, campaign) = await NewCampaign("Ai");
        var proposal = (await source.GetCurrentIcpAsync(campaign.Id)).AsProposal();

        source.SimulateProposalChange(campaign.Id);       // başka bir istemci öneriyi değiştirdi
        var problem = await Problem(() => source.ApproveIcpAsync(campaign.Id,
            new ApproveIcpRequestDto(proposal.ProposalId, proposal.ProposalVersion, proposal.Profile)));

        Assert.Equal(ProblemKind.IcpVersionConflict, problem.Kind);
        Assert.Equal("urn:leaddiscovery:problem:icp-version-conflict", problem.Type);
        Assert.DoesNotContain(proposal.ProposalVersion, problem.Message);
        Assert.Empty(problem.Errors);
        Assert.False(string.IsNullOrWhiteSpace(problem.TraceId));

        // Güncel sürümü yeniden yükleyen istemci onaylayabilir.
        var reloaded = (await source.GetCurrentIcpAsync(campaign.Id)).AsProposal();
        Assert.NotEqual(proposal.ProposalVersion, reloaded.ProposalVersion);
        var approved = await source.ApproveIcpAsync(campaign.Id, new ApproveIcpRequestDto(reloaded.ProposalId, reloaded.ProposalVersion, proposal.Profile));
        Assert.Equal("Approved", approved.Status);
    }

    [Fact]
    public async Task A_superseded_proposal_cannot_be_approved()
    {
        var (source, campaign) = await NewCampaign("Ai");
        var old = (await source.GetCurrentIcpAsync(campaign.Id)).AsProposal();

        var fresh = await source.ProposeIcpAsync(campaign.Id, new IcpProposeRequestDto("Manual", null));

        // Eski öneri artık güncel değil: kimliği tanınmaz (404), güncel öneri ise yeni sürümle onaylanabilir.
        var problem = await Problem(() => source.ApproveIcpAsync(campaign.Id, new ApproveIcpRequestDto(old.ProposalId, old.ProposalVersion, old.Profile)));
        Assert.Equal(ProblemKind.NotFound, problem.Kind);
        Assert.Equal("Approved", (await source.ApproveIcpAsync(campaign.Id, new ApproveIcpRequestDto(fresh.ProposalId, fresh.ProposalVersion, old.Profile))).Status);
    }

    [Fact]
    public async Task Missing_version_or_arrays_are_validation_errors_keyed_by_request_paths()
    {
        var (source, campaign) = await NewCampaign("Ai");
        var proposal = (await source.GetCurrentIcpAsync(campaign.Id)).AsProposal();
        var broken = proposal.Profile with { NegativeKeywords = null!, NeedSignals = null! };

        var problem = await Problem(() => source.ApproveIcpAsync(campaign.Id, new ApproveIcpRequestDto(proposal.ProposalId, "  ", broken)));

        Assert.Equal(ProblemKind.Validation, problem.Kind);
        Assert.Equal(new[] { "profile.needSignals", "profile.negativeKeywords", "proposalVersion" }, problem.Errors.Keys.Order(StringComparer.Ordinal));
        Assert.All(problem.Errors.Values.SelectMany(v => v), message => Assert.Matches("^[\x20-\x7E]+$", message));   // teknik İngilizce metin: kullanıcıya gösterilmez
    }

    [Fact]
    public async Task Countries_must_be_iso_codes_and_platforms_must_be_source_types()
    {
        var (source, campaign) = await NewCampaign("Ai");
        var proposal = (await source.GetCurrentIcpAsync(campaign.Id)).AsProposal();
        var bad = proposal.Profile with { Countries = ["Britain"], PlatformSuggestions = ["Reddit (örnek)"] };

        var problem = await Problem(() => source.ApproveIcpAsync(campaign.Id, new ApproveIcpRequestDto(proposal.ProposalId, proposal.ProposalVersion, bad)));

        Assert.Equal(new[] { "profile.countries", "profile.platformSuggestions" }, problem.Errors.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Missing_foreign_and_unproposed_resources_all_return_the_same_404()
    {
        var (source, campaign) = await NewCampaign("Ai");
        var proposal = (await source.GetCurrentIcpAsync(campaign.Id)).AsProposal();
        var request = new ApproveIcpRequestDto(proposal.ProposalId, proposal.ProposalVersion, proposal.Profile);

        var unknownCampaign = await Problem(() => source.ApproveIcpAsync(DemoIds.Unknown, request));
        var foreignProposal = await Problem(() => source.ApproveIcpAsync(DemoIds.FintechCampaign, request));   // başka kampanyanın önerisi
        var unknownProposal = await Problem(() => source.ApproveIcpAsync(campaign.Id, request with { ProposalId = DemoIds.Unknown }));
        var withoutIcp = await Problem(async () =>
        {
            var s = TestSupport.NewDemoSource();
            var p = await s.CreateProductAsync(Product());
            var c = await s.CreateCampaignAsync(new CampaignCreateDto(p.Id, "Önerisiz", null));
            await s.GetCurrentIcpAsync(c.Id);            // GET .../icp: öneri yoksa 404
        });

        Assert.All(new[] { unknownCampaign, foreignProposal, unknownProposal, withoutIcp }, p =>
        {
            Assert.Equal(ProblemKind.NotFound, p.Kind);
            Assert.Equal("urn:leaddiscovery:problem:not-found", p.Type);
        });
    }

    [Fact]
    public async Task Updating_the_product_replaces_it_and_refreshes_the_campaign_summary()
    {
        var source = TestSupport.NewDemoSource();
        var before = await source.GetProductAsync(DemoIds.B2BProduct);
        var write = new ProductWriteDto("PayBridge v2", before.Description, null, "FR", null, 100m, 900m, "EUR", "B2B", ["SaaS"], null);

        var updated = await source.UpdateProductAsync(DemoIds.B2BProduct, write);
        var campaign = await source.GetCampaignAsync(DemoIds.B2BCampaign);

        Assert.Equal(before.Id, updated.Id);
        Assert.Equal(before.CreatedAt, updated.CreatedAt);
        Assert.Equal(Now, updated.UpdatedAt);
        Assert.Null(updated.SolvedProblem);                  // PUT tam kaynağı değiştirir
        Assert.Equal(("PayBridge v2", "FR"), (campaign.Product.Name, campaign.Product.Country));
    }

    [Fact]
    public async Task Product_validation_follows_the_v1_rules()
    {
        var source = TestSupport.NewDemoSource();
        var bad = new ProductWriteDto("", "", new string('x', 2001), "gb", new string('r', 101), 50m, 10m, null, "B2X", ["SaaS", "saas"], new string('n', 4001));

        var problem = await Problem(() => source.CreateProductAsync(bad));

        Assert.Equal(ProblemKind.Validation, problem.Kind);
        Assert.Equal(
            new[] { "currency", "description", "maxPrice", "name", "notes", "region", "salesModel", "solvedProblem", "targetIndustries" },
            problem.Errors.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_price_requires_a_currency_and_an_unknown_product_is_a_404()
    {
        var source = TestSupport.NewDemoSource();

        var noCurrency = await Problem(() => source.CreateProductAsync(Product() with { MinPrice = 5m }));
        var missing = await Problem(() => source.UpdateProductAsync(DemoIds.Unknown, Product()));

        Assert.Contains("currency", noCurrency.Errors.Keys);
        Assert.Equal(ProblemKind.NotFound, missing.Kind);
    }

    [Fact]
    public async Task Product_codes_must_be_real_iso_members_not_only_well_shaped()
    {
        var source = TestSupport.NewDemoSource();

        var badCountry = await Problem(() => source.CreateProductAsync(Product() with { Country = "ZZ" }));
        var badCurrency = await Problem(() => source.CreateProductAsync(Product() with { Currency = "XZY" }));

        Assert.Contains("country", badCountry.Errors.Keys);
        Assert.Contains("currency", badCurrency.Errors.Keys);
    }

    [Fact]
    public async Task Valid_lowercase_country_and_currency_codes_are_normalized_before_storage()
    {
        var source = TestSupport.NewDemoSource();

        var product = await source.CreateProductAsync(Product() with { Country = "gb", Currency = "gbp" });

        Assert.Equal("GB", product.Country);
        Assert.Equal("GBP", product.Currency);
    }

    [Fact]
    public async Task Approval_rejects_a_non_guid_proposal_id_and_a_non_iso_country()
    {
        var source = TestSupport.NewDemoSource();
        var proposal = await source.GetCurrentIcpAsync(DemoIds.B2BCampaign);

        var badId = await Problem(() => source.ApproveIcpAsync(
            DemoIds.B2BCampaign,
            new ApproveIcpRequestDto("not-a-guid", proposal.AsProposal().ProposalVersion, proposal.AsProposal().Profile)));
        var badCountry = await Problem(() => source.ApproveIcpAsync(
            DemoIds.B2BCampaign,
            new ApproveIcpRequestDto(
                proposal.AsProposal().ProposalId,
                proposal.AsProposal().ProposalVersion,
                proposal.AsProposal().Profile with { Countries = ["ZZ"] })));

        Assert.Contains("proposalId", badId.Errors.Keys);
        Assert.Contains("profile.countries", badCountry.Errors.Keys);
    }

    [Fact]
    public async Task Campaign_creation_requires_a_name_and_an_existing_product()
    {
        var source = TestSupport.NewDemoSource();

        var noName = await Problem(() => source.CreateCampaignAsync(new CampaignCreateDto(DemoIds.FintechProduct, "   ", null)));
        var noProduct = await Problem(() => source.CreateCampaignAsync(new CampaignCreateDto(DemoIds.Unknown, "Ad", null)));

        Assert.Contains("name", noName.Errors.Keys);
        Assert.Equal(ProblemKind.NotFound, noProduct.Kind);
    }

    [Fact]
    public async Task Campaign_list_paging_is_bounded_like_the_contract()
    {
        var source = TestSupport.NewDemoSource();

        var page = await source.GetCampaignsAsync(1, 1);
        var tooBig = await Problem(() => source.GetCampaignsAsync(1, 101));

        Assert.Equal((1, 1, 2), (page.Page, page.Items.Count, page.TotalCount));
        Assert.Contains("pageSize", tooBig.Errors.Keys);
    }

    [Fact]
    public async Task Each_source_instance_is_isolated()
    {
        var a = TestSupport.NewDemoSource();
        var b = TestSupport.NewDemoSource();

        var product = await a.CreateProductAsync(Product());
        await a.CreateCampaignAsync(new CampaignCreateDto(product.Id, "A", null));

        Assert.Equal(3, (await a.GetCampaignsAsync()).TotalCount);
        Assert.Equal(2, (await b.GetCampaignsAsync()).TotalCount);
    }

    private static IEnumerable<IReadOnlyList<string>> AllArrays(IcpProfileDto p)
    {
        yield return p.Segments;
        yield return p.Countries;
        yield return p.Industries;
        yield return p.SubIndustries;
        yield return p.CompanySizes;
        yield return p.JobTitles;
        yield return p.Interests;
        yield return p.PositiveKeywords;
        yield return p.NegativeKeywords;
        yield return p.PlatformSuggestions;
        yield return p.NeedSignals;
    }
}
