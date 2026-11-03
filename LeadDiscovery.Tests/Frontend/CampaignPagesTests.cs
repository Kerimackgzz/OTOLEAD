using System.Net;
using LeadDiscovery.Tests.Frontend.Hosting;
using LeadDiscovery.Web.ViewModels.Adapters;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Tests.Frontend;

public class CampaignHostFixture : FrontendHostFixture
{
    protected override void ConfigureServices(IServiceCollection services) => services.AddDemoWorkspace();
}

/// <summary>Kampanya listesi, ürün formu ve ICP sayfaları (FRONT-02) — gerçek Razor hattı + DEMO veri kaynağı (v1 şekli).</summary>
public sealed class CampaignPagesTests : IClassFixture<CampaignHostFixture>
{
    private const string FintechIcp = $"/campaigns/{DemoIds.FintechCampaign}/icp";
    private const string B2BIcp = $"/campaigns/{DemoIds.B2BCampaign}/icp";
    private const string B2BEdit = $"/campaigns/{DemoIds.B2BCampaign}/edit";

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
        FintechIcp,
        B2BIcp,
        $"/campaigns/{DemoIds.FintechCampaign}/edit"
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
            services.AddWorkspaceDataSource(_ => new TestWorkspaceSource(TestSupport.NewDemoSource()) { IsDemoOverride = false });
        });
        using var client = live.CreateClient();

        var doc = await client.GetDocumentAsync("/campaigns");

        Assert.Null(doc.QuerySelector(".demo-banner"));
        Assert.Contains("Canlı veri", doc.QuerySelector("footer")!.TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/campaigns/yok/icp")]
    [InlineData("/campaigns/yok/edit")]
    [InlineData("/campaigns/tamamen/yok/bir/yol")]
    [InlineData($"/campaigns/{DemoIds.Unknown}/icp")]
    public async Task Unknown_campaign_pages_are_helpful_404s(string url)
    {
        var response = await Client().GetAsync(new Uri(url, UriKind.Relative));
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("bulunamadı", doc.QuerySelector("h1")!.TextContent, StringComparison.Ordinal);
        Assert.NotNull(doc.QuerySelector("main a[href='/campaigns'], main a[href='/']"));
    }

    [Fact]
    public async Task Campaign_list_shows_both_seed_campaigns_with_v1_status_and_actions()
    {
        var doc = await Client().GetDocumentAsync("/campaigns");

        var rows = doc.QuerySelectorAll("tbody tr");
        Assert.True(rows.Length >= 2);
        var fintech = rows.Single(r => r.TextContent.Contains("Kart ve bütçe uygulaması"));
        Assert.Contains("Sonuçlar hazır", fintech.TextContent);
        Assert.Contains("İngiltere", fintech.TextContent);
        Assert.NotNull(fintech.QuerySelector(".badge-demo"));          // containsMockData

        var draft = rows.Single(r => r.TextContent.Contains("Ödeme altyapısı"));
        Assert.Contains("ICP onay bekliyor", draft.TextContent);
        Assert.Contains("Almanya", draft.TextContent);
        Assert.Null(draft.QuerySelector("a[href$='/leads']"));     // aday yokken "Sonuçlar" bağlantısı sunulmaz
    }

    [Fact]
    public async Task Home_is_the_campaign_list()
    {
        var doc = await Client().GetDocumentAsync("/");

        Assert.Equal("Kampanyalar", doc.QuerySelector("h1")!.TextContent.Trim());
    }

    [Fact]
    public async Task New_campaign_form_marks_required_fields_and_offers_iso_countries_and_the_icp_choice()
    {
        var doc = await Client().GetDocumentAsync("/campaigns/new");

        Assert.Contains("(zorunlu)", doc.QuerySelector("label[for=Name]")!.TextContent);
        Assert.Contains("(zorunlu)", doc.QuerySelector("label[for=Description]")!.TextContent);
        Assert.Contains("(isteğe bağlı)", doc.QuerySelector("label[for=Country]")!.TextContent);
        Assert.Contains("(isteğe bağlı)", doc.QuerySelector("label[for=CampaignName]")!.TextContent);
        Assert.Equal(2, doc.QuerySelectorAll("input[name=SalesModel]").Length);
        Assert.NotNull(doc.QuerySelector("#UseIcpProposal"));
        Assert.NotNull(doc.QuerySelector("input[name=__RequestVerificationToken]"));
        Assert.Equal("Ürün veya hizmet adını girin.", doc.QuerySelector("#Name")!.GetAttribute("data-val-required"));

        var country = doc.QuerySelector("select#Country")!;
        Assert.Contains("GB", country.QuerySelectorAll("option").Select(o => o.GetAttribute("value")));
        Assert.Contains("İngiltere (GB)", country.QuerySelectorAll("option").Select(o => o.TextContent.Trim()));
        Assert.All(country.QuerySelectorAll("option").Select(o => o.GetAttribute("value")), v => Assert.Matches("^([A-Z]{2})?$", v!));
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
        fields["CampaignName"] = "Hollanda denemesi";
        fields["Country"] = "NL";
        fields["MinPrice"] = "10";
        fields["MaxPrice"] = "1500.50";        // tr-TR sunucuda bile doğru okunmalı
        fields["Currency"] = "EUR";
        fields["TargetIndustries"] = "E-ticaret\nSaaS";

        var response = await client.PostFormAsync("/campaigns/new", "/campaigns/new", fields);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        Assert.Matches(@"^/campaigns/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/icp$", location);

        var icp = await client.GetDocumentAsync(location);
        Assert.Contains("Kampanya oluşturuldu", icp.QuerySelector(".notice-ok")!.TextContent);
        Assert.Contains("Hollanda denemesi", icp.QuerySelector("h1")!.TextContent);          // isteğe bağlı kampanya adı
        Assert.Contains("Akış Ürünü", icp.QuerySelector(".campaign-head__meta")!.TextContent);
        Assert.Contains("Yapay zekâ çıktısı değil", icp.QuerySelector(".icp-aside")!.TextContent);
        Assert.Equal("NL", icp.QuerySelector("#Countries")!.TextContent.Trim());
        Assert.Equal("E-ticaret\nSaaS", icp.QuerySelector("#Industries")!.TextContent.Trim());
        Assert.Contains("deterministic-mock", icp.QuerySelector(".icp-aside")!.TextContent);       // sağlayıcı bilgisi

        var edit = await client.GetDocumentAsync(location.Replace("/icp", "/edit"));
        Assert.Equal("1500.5", edit.QuerySelector("#MaxPrice")!.GetAttribute("value"));
        Assert.Equal("EUR", edit.QuerySelector("#Currency option[selected]")!.GetAttribute("value"));
        Assert.Equal("NL", edit.QuerySelector("#Country option[selected]")!.GetAttribute("value"));
    }

    [Fact]
    public async Task The_campaign_name_defaults_to_the_product_name()
    {
        var client = Client();
        var location = (await client.PostFormAsync("/campaigns/new", "/campaigns/new", ValidProduct("Ad Boşken"))).Headers.Location!.ToString();

        Assert.Contains("Ad Boşken", (await client.GetDocumentAsync(location)).QuerySelector("h1")!.TextContent);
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
        Assert.Null(icp.QuerySelector(".icp-aside .badge-demo"));              // sağlayıcı çalışmadı: sahte isMock/DEMO rozeti yok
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
    public async Task Icp_page_shows_ten_editors_platform_choices_the_mock_label_and_an_unapproved_notice()
    {
        var doc = await Client().GetDocumentAsync(B2BIcp);

        Assert.Equal(10, doc.QuerySelectorAll("fieldset[data-tag-editor]").Length);
        Assert.NotNull(doc.QuerySelector("#NeedSignals"));                       // v1: needSignals de bir ICP kriteridir
        Assert.Contains("Onaylamadığınız hiçbir kriter uygulanmaz", doc.QuerySelector(".page-header")!.TextContent);
        Assert.Contains("Henüz onaylanmadı", doc.QuerySelector(".notice-info")!.TextContent);
        Assert.NotNull(doc.QuerySelector(".icp-aside .badge-demo"));
        Assert.Contains("ICP'yi onayla", doc.QuerySelector("button[type=submit]")!.TextContent);

        var industries = doc.QuerySelector("#Industries")!.Closest("fieldset")!;
        Assert.Contains("E-ticaret", industries.GetAttribute("data-suggested"));
        Assert.Equal("true", industries.GetAttribute("data-track-origin"));
        Assert.Equal("Sektörler", industries.QuerySelector("legend")!.TextContent);

        // Mecralar profilin on birinci dizisidir: onay kutuları, önerilenler işaretli, Mock seçeneği yok.
        var platforms = doc.QuerySelectorAll("input[type=checkbox][name=PlatformSuggestions]").ToDictionary(c => c.GetAttribute("value")!, c => c.HasAttribute("checked"));
        Assert.True(platforms["LinkedIn"]);
        Assert.True(platforms["CompanyWebsite"]);
        Assert.False(platforms["Reddit"]);
        Assert.False(platforms.ContainsKey("Mock"));

        // Kendi sayfası olmayan adımlar bağlantı değildir ve nerede gerçekleştiklerini söyler ("yakında" denmez: çalışıyorlar).
        var steps = doc.QuerySelectorAll("ol.steps li").Select(li => li.TextContent).ToList();
        Assert.Equal(5, steps.Count);
        Assert.DoesNotContain(steps, s => s.Contains("yakında", StringComparison.Ordinal));
        Assert.Contains(steps, s => s.Contains("Kaynaklar", StringComparison.Ordinal) && s.Contains("(ICP'de seçilir)", StringComparison.Ordinal));
        Assert.Contains(steps, s => s.Contains("Araştırma", StringComparison.Ordinal) && s.Contains("(otomatik)", StringComparison.Ordinal));
        Assert.Contains(steps, s => s.Contains("Ön filtre", StringComparison.Ordinal) && s.Contains("(otomatik)", StringComparison.Ordinal));
        Assert.Empty(doc.QuerySelectorAll("ol.steps li:not(:first-child):not(:last-child) a"));
        Assert.Equal("step", doc.QuerySelector("ol.steps li.is-current a")!.GetAttribute("aria-current"));
    }

    [Fact]
    public async Task The_form_carries_the_opaque_proposal_id_and_version_as_raw_hidden_fields()
    {
        var doc = await Client().GetDocumentAsync(B2BIcp);

        Assert.Equal(DemoIds.B2BProposal, doc.QuerySelector("input[type=hidden][name=ProposalId]")!.GetAttribute("value"));
        Assert.Equal("pv_demo0001", doc.QuerySelector("input[type=hidden][name=ProposalVersion]")!.GetAttribute("value"));
        Assert.Null(doc.QuerySelector("[name=UserEdits], [name^=userEdits]"));
        Assert.Null(doc.QuerySelector("#proposal-changed"));
    }

    [Fact]
    public async Task Approved_icp_is_shown_with_revision_and_provenance()
    {
        var doc = await Client().GetDocumentAsync(FintechIcp);

        Assert.Contains("ICP onaylandı · revizyon 2", doc.QuerySelector(".notice-ok")!.TextContent);
        Assert.Contains("Öneriye göre 1 kriter eklendi, 0 kriter kaldırıldı", doc.QuerySelector(".notice-ok")!.TextContent);
        Assert.Contains("Değişiklikleri onayla", doc.QuerySelector("button.btn-primary[type=submit]")!.TextContent);
        Assert.Contains("reklam", doc.QuerySelector("#NegativeKeywords")!.TextContent);
        Assert.Contains("mock-icp-v1", doc.QuerySelector(".icp-aside")!.TextContent);
        Assert.NotNull(doc.QuerySelector("a[href$='/campaigns']"));
    }

    [Fact]
    public async Task Approving_saves_a_new_revision_and_empty_approval_is_refused()
    {
        var client = Client();
        var location = (await client.PostFormAsync("/campaigns/new", "/campaigns/new", ValidProduct("Onay Akışı"))).Headers.Location!.ToString();
        var icp = await client.GetDocumentAsync(location);
        var token = new Dictionary<string, string>
        {
            ["ProposalId"] = icp.QuerySelector("input[name=ProposalId]")!.GetAttribute("value")!,
            ["ProposalVersion"] = icp.QuerySelector("input[name=ProposalVersion]")!.GetAttribute("value")!
        };

        // Boş onay reddedilir.
        var refused = await client.PostFormAsync(location, location, new Dictionary<string, string>(token));
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Contains("en az bir kriter", (await HtmlClient.ParseAsync(refused)).QuerySelector(".validation-summary-errors")!.TextContent);

        // Geçerli onay → PRG.
        var approved = await client.PostFormAsync(location, location, new Dictionary<string, string>(token) { ["Industries"] = "Fintech\nSaaS", ["NegativeKeywords"] = "trading" });
        Assert.Equal(HttpStatusCode.Redirect, approved.StatusCode);

        var after = await client.GetDocumentAsync(location);
        Assert.Contains("ICP onaylandı (revizyon 2)", after.QuerySelector(".notice-ok")!.TextContent);
        Assert.Equal("Fintech\nSaaS", after.QuerySelector("#Industries")!.TextContent.Trim());

        var again = await client.PostFormAsync(location, location, new Dictionary<string, string>(token) { ["Industries"] = "Fintech" });
        var second = await client.GetDocumentAsync(again.Headers.Location!.ToString());
        Assert.Contains("revizyon 3", second.QuerySelector(".notice-ok")!.TextContent);
    }

    [Fact]
    public async Task Platform_checkboxes_are_sent_as_the_eleventh_array()
    {
        var spy = new TestWorkspaceSource(TestSupport.NewDemoSource());
        await using var host = await FrontendTestHost.StartAsync(services =>
        {
            services.AddWorkspaceDataSource(_ => spy);
        });
        using var client = host.CreateClient();

        var fields = new List<KeyValuePair<string, string>>
        {
            new("ProposalId", DemoIds.B2BProposal),
            new("ProposalVersion", "pv_demo0001"),
            new("Industries", "SaaS"),
            new("PlatformSuggestions", "LinkedIn"),
            new("PlatformSuggestions", "Reddit")
        };
        var response = await client.PostFormPairsAsync(B2BIcp, B2BIcp, fields);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(new[] { "LinkedIn", "Reddit" }, spy.LastApproval!.Profile.PlatformSuggestions);
        Assert.Equal(new[] { "SaaS" }, spy.LastApproval.Profile.Industries);
        Assert.All(new[] { spy.LastApproval.Profile.Segments, spy.LastApproval.Profile.NeedSignals, spy.LastApproval.Profile.JobTitles }, Assert.Empty);   // gönderilmeyenler bilinçli boş
    }

    [Fact]
    public async Task A_rejected_approval_keeps_what_the_user_typed()
    {
        var client = Client();
        var tooLong = new string('x', 90);

        var response = await client.PostFormAsync(FintechIcp, FintechIcp, new()
        {
            ["ProposalId"] = DemoIds.FintechProposal,
            ["ProposalVersion"] = "pv_demo0001",
            ["Industries"] = tooLong,
            ["NegativeKeywords"] = "korunan"
        });
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(tooLong, doc.QuerySelector("#Industries")!.TextContent.Trim());
        Assert.Equal("korunan", doc.QuerySelector("#NegativeKeywords")!.TextContent.Trim());
        Assert.Contains("en fazla 80 karakter", doc.QuerySelector(".validation-summary-errors")!.TextContent);
    }

    [Fact]
    public async Task A_non_iso_country_is_reported_on_the_countries_field()
    {
        var client = Client();

        var response = await client.PostFormAsync(B2BIcp, B2BIcp, new()
        {
            ["ProposalId"] = DemoIds.B2BProposal,
            ["ProposalVersion"] = "pv_demo0001",
            ["Countries"] = "İngiltere"
        });
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Contains("ISO ülke kodu", doc.QuerySelector(".validation-summary-errors")!.TextContent);
        Assert.Contains("input-validation-error", doc.QuerySelector("#Countries")!.ClassName);
        Assert.Equal("İngiltere", doc.QuerySelector("#Countries")!.TextContent.Trim());
    }

    [Fact]
    public async Task Editing_the_product_prefills_the_form_and_saves()
    {
        var client = Client();
        var edit = await client.GetDocumentAsync(B2BEdit);

        Assert.StartsWith("PayBridge", edit.QuerySelector("#Name")!.GetAttribute("value"));
        Assert.Equal("500", edit.QuerySelector("#MinPrice")!.GetAttribute("value"));
        Assert.Equal("DE", edit.QuerySelector("#Country option[selected]")!.GetAttribute("value"));
        Assert.True(edit.QuerySelector("input[name=SalesModel][value=B2B]")!.HasAttribute("checked"));
        Assert.Null(edit.QuerySelector("#UseIcpProposal"));
        Assert.Null(edit.QuerySelector("#CampaignName"));              // kampanya adı yalnızca oluşturmada
        Assert.Empty(edit.QuerySelectorAll("main .badge-demo"));       // ürün kullanıcı girdisidir: sahte DEMO/isMock rozeti yok

        var fields = ValidProduct("PayBridge v3");
        fields["SalesModel"] = "B2B";
        var saved = await client.PostFormAsync(B2BEdit, B2BEdit, fields);

        Assert.Equal(B2BIcp, saved.Headers.Location!.ToString());
        var list = await client.GetDocumentAsync("/campaigns");
        Assert.Contains("PayBridge v3", list.QuerySelector("tbody")!.TextContent);
    }
}
