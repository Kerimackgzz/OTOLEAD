using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using LeadDiscovery.Tests.Frontend.Hosting;
using LeadDiscovery.Web.ViewModels.Adapters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LeadDiscovery.Tests.Frontend;

public class CampaignHostFixture : FrontendHostFixture
{
    protected override void ConfigureServices(IServiceCollection services) => services.AddDemoWorkspace();
}

/// <summary>Kampanya listesi, ürün formu ve ICP sayfaları (FRONT-02) — gerçek Razor hattı + DEMO veri kaynağı.</summary>
public sealed class CampaignPagesTests : IClassFixture<CampaignHostFixture>
{
    private readonly CampaignHostFixture _fixture;

    public CampaignPagesTests(CampaignHostFixture fixture) => _fixture = fixture;

    private HttpClient Client() => _fixture.CreateClient();

    private static Dictionary<string, string> ValidProduct(string name = "Test Ürünü") => new()
    {
        ["Name"] = name,
        ["Description"] = "Açıklama",
        ["SalesModel"] = "B2C",
        ["UseIcpProposal"] = "true"
    };

    public static TheoryData<string> Pages() => new()
    {
        "/campaigns",
        "/campaigns/new",
        "/campaigns/cmp-demo-fintech/icp",
        "/campaigns/cmp-demo-b2b/icp",
        "/campaigns/cmp-demo-fintech/edit"
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Campaign_pages_pass_the_accessibility_and_structure_audit(string url)
    {
        PageAudit.AssertAll(await Client().GetDocumentAsync(url), url);
    }

    [Fact]
    public async Task Demo_banner_follows_the_data_source_flag_not_a_hardcoded_value()
    {
        await using var live = await FrontendTestHost.StartAsync(services =>
        {
            services.AddDemoWorkspace();
            services.RemoveAll<IWorkspaceDataSource>();
            services.AddSingleton<IWorkspaceDataSource>(new NonDemoSource(TestSupport.NewDemoSource()));
        });
        using var client = live.CreateClient();

        var doc = await client.GetDocumentAsync("/campaigns");

        Assert.Null(doc.QuerySelector(".demo-banner"));
        Assert.Contains("Canlı veri", doc.QuerySelector("footer")!.TextContent, StringComparison.Ordinal);
    }

    private sealed class NonDemoSource : IWorkspaceDataSource
    {
        private readonly IWorkspaceDataSource _inner;
        public NonDemoSource(IWorkspaceDataSource inner) => _inner = inner;
        public bool IsDemo => false;
        public Task<IReadOnlyList<CampaignDto>> GetCampaignsAsync(CancellationToken ct = default) => _inner.GetCampaignsAsync(ct);
        public Task<CampaignDto?> GetCampaignAsync(string id, CancellationToken ct = default) => _inner.GetCampaignAsync(id, ct);
        public Task<ProductInputDto?> GetProductAsync(string id, CancellationToken ct = default) => _inner.GetProductAsync(id, ct);
        public Task<CampaignDto> CreateCampaignAsync(ProductInputDto p, bool propose, CancellationToken ct = default) => _inner.CreateCampaignAsync(p, propose, ct);
        public Task UpdateProductAsync(string id, ProductInputDto p, CancellationToken ct = default) => _inner.UpdateProductAsync(id, p, ct);
        public Task<IcpProposalDto?> GetIcpProposalAsync(string id, CancellationToken ct = default) => _inner.GetIcpProposalAsync(id, ct);
        public Task<ApprovedIcpDto?> GetApprovedIcpAsync(string id, CancellationToken ct = default) => _inner.GetApprovedIcpAsync(id, ct);
        public Task<ApprovedIcpDto> ApproveIcpAsync(string id, ApproveIcpRequestDto r, CancellationToken ct = default) => _inner.ApproveIcpAsync(id, r, ct);
        public Task<LeadPageDto> GetLeadsAsync(string id, LeadQuery q, CancellationToken ct = default) => _inner.GetLeadsAsync(id, q, ct);
        public Task<LeadDetailDto?> GetLeadAsync(string id, string leadId, CancellationToken ct = default) => _inner.GetLeadAsync(id, leadId, ct);
    }

    [Theory]
    [InlineData("/campaigns/yok/icp")]
    [InlineData("/campaigns/yok/edit")]
    [InlineData("/campaigns/tamamen/yok/bir/yol")]
    public async Task Unknown_campaign_pages_are_helpful_404s(string url)
    {
        var response = await Client().GetAsync(new Uri(url, UriKind.Relative));
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("bulunamadı", doc.QuerySelector("h1")!.TextContent, StringComparison.Ordinal);
        Assert.NotNull(doc.QuerySelector("main a[href='/campaigns'], main a[href='/']"));
    }

    [Fact]
    public async Task Campaign_list_shows_both_seed_campaigns_with_labels_and_actions()
    {
        var doc = await Client().GetDocumentAsync("/campaigns");

        var rows = doc.QuerySelectorAll("tbody tr");
        Assert.True(rows.Length >= 2);
        var fintech = rows.Single(r => r.TextContent.Contains("Kart ve bütçe uygulaması"));
        Assert.Contains("Sonuçlar hazır", fintech.TextContent);
        Assert.NotNull(fintech.QuerySelector(".badge-demo"));

        var draft = rows.Single(r => r.TextContent.Contains("Ödeme altyapısı"));
        Assert.Contains("ICP taslağı", draft.TextContent);
        Assert.Null(draft.QuerySelector("a[href$='/leads']"));     // aday yokken "Sonuçlar" bağlantısı sunulmaz
    }

    [Fact]
    public async Task Home_is_the_campaign_list()
    {
        var doc = await Client().GetDocumentAsync("/");

        Assert.Equal("Kampanyalar", doc.QuerySelector("h1")!.TextContent.Trim());
    }

    [Fact]
    public async Task New_campaign_form_marks_required_fields_and_offers_the_icp_choice()
    {
        var doc = await Client().GetDocumentAsync("/campaigns/new");

        Assert.Contains("(zorunlu)", doc.QuerySelector("label[for=Name]")!.TextContent);
        Assert.Contains("(zorunlu)", doc.QuerySelector("label[for=Description]")!.TextContent);
        Assert.Contains("(isteğe bağlı)", doc.QuerySelector("label[for=Country]")!.TextContent);
        Assert.Equal(2, doc.QuerySelectorAll("input[name=SalesModel]").Length);
        Assert.NotNull(doc.QuerySelector("#UseIcpProposal"));
        Assert.NotNull(doc.QuerySelector("input[name=__RequestVerificationToken]"));
        Assert.Equal("Ürün veya hizmet adını girin.", doc.QuerySelector("#Name")!.GetAttribute("data-val-required"));
    }

    [Fact]
    public async Task Invalid_submission_redisplays_the_form_with_turkish_errors_and_keeps_input()
    {
        var client = Client();
        var response = await client.PostFormAsync("/campaigns/new", "/campaigns/new", new()
        {
            ["Name"] = "Yarım kalan",
            ["Description"] = "",
            ["SalesModel"] = "",
            ["MinPrice"] = "500",
            ["MaxPrice"] = "100"
        });
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = doc.QuerySelector(".validation-summary-errors")!.TextContent;
        Assert.Contains("Ürünü kısaca açıklayın.", summary);
        Assert.Contains("Satış modelini seçin.", summary);
        Assert.Contains("En yüksek fiyat, en düşük fiyattan küçük olamaz.", summary);
        Assert.Contains("Fiyat girdiyseniz para birimini seçin.", summary);
        Assert.Equal("Yarım kalan", doc.QuerySelector("#Name")!.GetAttribute("value"));
        Assert.Equal("500", doc.QuerySelector("#MinPrice")!.GetAttribute("value"));
        Assert.Contains("input-validation-error", doc.QuerySelector("#MaxPrice")!.ClassName);
    }

    [Fact]
    public async Task Post_without_an_antiforgery_token_is_rejected()
    {
        var response = await Client().PostAsync("/campaigns/new", new FormUrlEncodedContent(ValidProduct()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Creating_a_campaign_redirects_to_its_icp_with_a_success_notice()
    {
        var client = Client();
        var fields = ValidProduct("Akış Ürünü");
        fields["Country"] = "Hollanda";
        fields["MinPrice"] = "10";
        fields["MaxPrice"] = "1500.50";        // tr-TR sunucuda bile doğru okunmalı
        fields["Currency"] = "EUR";
        fields["TargetIndustries"] = "E-ticaret\nSaaS";

        var response = await client.PostFormAsync("/campaigns/new", "/campaigns/new", fields);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        Assert.Matches(@"^/campaigns/cmp-demo-new-\d+/icp$", location);

        var icp = await client.GetDocumentAsync(location);
        Assert.Contains("Kampanya oluşturuldu", icp.QuerySelector(".notice-ok")!.TextContent);
        Assert.Contains("Akış Ürünü", icp.QuerySelector("h1")!.TextContent);
        Assert.Contains("Yapay zekâ çıktısı değil", icp.QuerySelector(".icp-aside")!.TextContent);
        Assert.Equal("Hollanda", icp.QuerySelector("#Countries")!.TextContent.Trim());
        Assert.Equal("E-ticaret\nSaaS", icp.QuerySelector("#Industries")!.TextContent.Trim());

        var edit = await client.GetDocumentAsync(location.Replace("/icp", "/edit"));
        Assert.Equal("1500.5", edit.QuerySelector("#MaxPrice")!.GetAttribute("value"));
        Assert.Equal("EUR", edit.QuerySelector("#Currency option[selected]")!.GetAttribute("value"));
    }

    [Fact]
    public async Task Turning_the_proposal_off_gives_a_manual_empty_icp()
    {
        var client = Client();
        var fields = ValidProduct("Manuel");
        fields["UseIcpProposal"] = "false";

        var location = (await client.PostFormAsync("/campaigns/new", "/campaigns/new", fields)).Headers.Location!.ToString();
        var icp = await client.GetDocumentAsync(location);

        Assert.Contains("Manuel ICP", icp.QuerySelector(".icp-aside")!.TextContent);
        Assert.Equal("", icp.QuerySelector("#Industries")!.TextContent.Trim());
        Assert.Empty(icp.QuerySelectorAll("[data-track-origin='true']"));     // öneri yok → "eklediğiniz" ayrımı yok
    }

    [Fact]
    public async Task Untrusted_text_is_html_encoded_everywhere_it_is_echoed()
    {
        var client = Client();
        var fields = ValidProduct("<script>alert(1)</script>");
        fields["TargetIndustries"] = "\"><img src=x onerror=alert(2)>";

        var location = (await client.PostFormAsync("/campaigns/new", "/campaigns/new", fields)).Headers.Location!.ToString();

        foreach (var url in new[] { location, "/campaigns", location.Replace("/icp", "/edit") })
        {
            var html = await client.GetStringAsync(url);
            Assert.DoesNotContain("<script>alert(1)", html);
            Assert.DoesNotContain("<img src=x", html);
            var doc = await HtmlClient.ParseHtmlAsync(html);
            Assert.Empty(doc.QuerySelectorAll("img[onerror]"));
            Assert.DoesNotContain(doc.QuerySelectorAll("script:not([src])"), s => s.TextContent.Contains("alert("));
        }
    }

    [Fact]
    public async Task Icp_page_shows_nine_editors_the_mock_label_and_an_unapproved_notice()
    {
        var doc = await Client().GetDocumentAsync("/campaigns/cmp-demo-b2b/icp");

        Assert.Equal(9, doc.QuerySelectorAll("fieldset[data-tag-editor]").Length);
        Assert.Contains("Onaylamadığınız hiçbir kriter uygulanmaz", doc.QuerySelector(".page-header")!.TextContent);
        Assert.Contains("Henüz onaylanmadı", doc.QuerySelector(".notice-info")!.TextContent);
        Assert.NotNull(doc.QuerySelector(".icp-aside .badge-demo"));
        Assert.Contains("ICP'yi onayla", doc.QuerySelector("button[type=submit]")!.TextContent);

        var industries = doc.QuerySelector("#Industries")!.Closest("fieldset")!;
        Assert.Contains("E-ticaret", industries.GetAttribute("data-suggested"));
        Assert.Equal("true", industries.GetAttribute("data-track-origin"));
        Assert.Equal("Sektörler", industries.QuerySelector("legend")!.TextContent);

        // Sonuç adımı henüz yok: bağlantı değil, "yakında" metni.
        var steps = doc.QuerySelectorAll("ol.steps li").Select(li => li.TextContent).ToList();
        Assert.Equal(5, steps.Count);
        Assert.All(steps.Where(s => s.Contains("Kaynaklar") || s.Contains("Araştırma") || s.Contains("Ön filtre")), s => Assert.Contains("yakında", s));
        Assert.Equal("step", doc.QuerySelector("ol.steps li.is-current a")!.GetAttribute("aria-current"));
    }

    [Fact]
    public async Task Approved_icp_is_shown_with_revision_and_provenance()
    {
        var doc = await Client().GetDocumentAsync("/campaigns/cmp-demo-fintech/icp");

        Assert.Contains("ICP onaylandı · revizyon 1", doc.QuerySelector(".notice-ok")!.TextContent);
        Assert.Contains("Değişiklikleri onayla", doc.QuerySelector("button[type=submit]")!.TextContent);
        Assert.Contains("reklam", doc.QuerySelector("#NegativeKeywords")!.TextContent);
    }

    [Fact]
    public async Task Approving_saves_a_new_revision_and_empty_approval_is_refused()
    {
        var client = Client();
        var location = (await client.PostFormAsync("/campaigns/new", "/campaigns/new", ValidProduct("Onay Akışı"))).Headers.Location!.ToString();
        var icp = await client.GetDocumentAsync(location);
        var proposalId = icp.QuerySelector("input[name=ProposalId]")!.GetAttribute("value")!;

        // Boş onay reddedilir.
        var refused = await client.PostFormAsync(location, location, new() { ["ProposalId"] = proposalId });
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Contains("en az bir kriter", (await HtmlClient.ParseAsync(refused)).QuerySelector(".validation-summary-errors")!.TextContent);

        // Geçerli onay → PRG.
        var approved = await client.PostFormAsync(location, location, new() { ["ProposalId"] = proposalId, ["Industries"] = "Fintech\nSaaS", ["NegativeKeywords"] = "trading" });
        Assert.Equal(HttpStatusCode.Redirect, approved.StatusCode);

        var after = await client.GetDocumentAsync(location);
        Assert.Contains("ICP onaylandı (revizyon 1)", after.QuerySelector(".notice-ok")!.TextContent);
        Assert.Equal("Fintech\nSaaS", after.QuerySelector("#Industries")!.TextContent.Trim());

        var again = await client.PostFormAsync(location, location, new() { ["ProposalId"] = proposalId, ["Industries"] = "Fintech" });
        var second = await client.GetDocumentAsync(again.Headers.Location!.ToString());
        Assert.Contains("revizyon 2", second.QuerySelector(".notice-ok")!.TextContent);
    }

    [Fact]
    public async Task A_rejected_approval_keeps_what_the_user_typed()
    {
        var client = Client();
        var url = "/campaigns/cmp-demo-fintech/icp";
        var tooLong = new string('x', 90);

        var response = await client.PostFormAsync(url, url, new() { ["ProposalId"] = "icp-demo-1", ["Industries"] = tooLong, ["NegativeKeywords"] = "korunan" });
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(tooLong, doc.QuerySelector("#Industries")!.TextContent.Trim());
        Assert.Equal("korunan", doc.QuerySelector("#NegativeKeywords")!.TextContent.Trim());
        Assert.Contains("en fazla 80 karakter", doc.QuerySelector(".validation-summary-errors")!.TextContent);
    }

    [Fact]
    public async Task Editing_the_product_prefills_the_form_and_saves()
    {
        var client = Client();
        var edit = await client.GetDocumentAsync("/campaigns/cmp-demo-b2b/edit");

        Assert.StartsWith("PayBridge", edit.QuerySelector("#Name")!.GetAttribute("value"));
        Assert.Equal("500", edit.QuerySelector("#MinPrice")!.GetAttribute("value"));
        Assert.True(edit.QuerySelector("input[name=SalesModel][value=B2B]")!.HasAttribute("checked"));
        Assert.Null(edit.QuerySelector("#UseIcpProposal"));

        var fields = ValidProduct("PayBridge v3");
        fields["SalesModel"] = "B2B";
        var saved = await client.PostFormAsync("/campaigns/cmp-demo-b2b/edit", "/campaigns/cmp-demo-b2b/edit", fields);

        Assert.Equal("/campaigns/cmp-demo-b2b/icp", saved.Headers.Location!.ToString());
        var list = await client.GetDocumentAsync("/campaigns");
        Assert.Contains("PayBridge v3", list.QuerySelector("tbody")!.TextContent);
    }
}
