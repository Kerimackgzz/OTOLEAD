using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using LeadDiscovery.Tests.Frontend.Hosting;
using LeadDiscovery.Web.ViewModels.Adapters;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Tests.Frontend;

public class LeadHostFixture : FrontendHostFixture
{
    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddDemoWorkspace();
        services.AddLeadWorkspace();
    }
}

/// <summary>Lead çalışma ekranı (FRONT-03), DEMO v1 fixture'ı üzerinde: üç bölge, backend skoru, filtre/sıralama/sayfa adresleri, detay.</summary>
public sealed class LeadPagesTests : IClassFixture<LeadHostFixture>
{
    private static readonly string Leads = $"/campaigns/{DemoIds.FintechCampaign}/leads";

    private readonly LeadHostFixture _fixture;

    public LeadPagesTests(LeadHostFixture fixture) => _fixture = fixture;

    private HttpClient Client() => _fixture.CreateClient();

    private static string Flat(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    public static TheoryData<string> AuditedPages() => new()
    {
        $"/campaigns/{DemoIds.FintechCampaign}/leads",
        $"/campaigns/{DemoIds.FintechCampaign}/leads?selected={DemoIds.Lead(8)}&prefilterDecision=NeedsReview&sort=score_asc",
        $"/campaigns/{DemoIds.FintechCampaign}/leads?category=Hot&category=Warm&platform=Reddit&minScore=60&maxScore=95",
        $"/campaigns/{DemoIds.FintechCampaign}/leads?q=bulunmayacak",
        $"/campaigns/{DemoIds.B2BCampaign}/leads",
        $"/campaigns/{DemoIds.FintechCampaign}/leads?demoState=error"
    };

    [Theory]
    [MemberData(nameof(AuditedPages))]
    public async Task Lead_pages_pass_the_accessibility_structure_and_demo_disclosure_audit(string url)
    {
        var response = await Client().GetAsync(url);
        var doc = await HtmlClient.ParseAsync(response);

        PageAudit.AssertAll(doc, url);
        PageAudit.AssertDemoDisclosed(doc);
    }

    [Fact]
    public async Task Unknown_campaign_is_a_helpful_404()
    {
        var response = await Client().GetAsync($"/campaigns/{DemoIds.Unknown}/leads");
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("bulunamadı", doc.QuerySelector("h1")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Campaign_pages_link_to_the_lead_screen()
    {
        var list = await Client().GetDocumentAsync("/campaigns");
        var row = list.QuerySelectorAll("tbody tr").Single(r => r.TextContent.Contains("Kart ve bütçe uygulaması", StringComparison.Ordinal));
        Assert.NotNull(row.QuerySelector($"a[href$='/campaigns/{DemoIds.FintechCampaign}/leads']"));

        var icp = await Client().GetDocumentAsync($"/campaigns/{DemoIds.FintechCampaign}/icp");
        Assert.NotNull(icp.QuerySelector($"ol.steps a[href$='/campaigns/{DemoIds.FintechCampaign}/leads']"));
    }

    [Fact]
    public async Task Lead_screen_has_three_regions_backend_sorted_rows_and_a_selected_lead()
    {
        var doc = await Client().GetDocumentAsync(Leads);

        Assert.NotNull(doc.QuerySelector("aside[aria-label=Filtreler]"));
        Assert.NotNull(doc.QuerySelector("section.workspace__results"));
        Assert.NotNull(doc.QuerySelector("aside#lead-detail"));

        var scores = doc.QuerySelectorAll("tr[data-lead-id] .score-num")
            .Select(e => int.Parse(Regex.Match(e.TextContent, @"\d+").Value, CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(new[] { 92, 87, 84, 78, 69, 66, 54, 47, 38, 33, 24, 12 }, scores);

        var selected = doc.QuerySelectorAll("tr.is-selected").Single();
        Assert.Equal(DemoIds.Lead(1), selected.GetAttribute("data-lead-id"));
        Assert.Equal("true", selected.GetAttribute("aria-current"));
        Assert.Equal("demo_gezgin_01", doc.QuerySelector("#lead-detail [data-detail-heading]")!.TextContent.Trim());
        Assert.Contains("1–12 / 12 aday", Flat(doc.QuerySelector(".results-bar__count")!.TextContent), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rows_state_the_backend_category_by_text_and_disclose_mock_data()
    {
        var doc = await Client().GetDocumentAsync(Leads);

        var categories = doc.QuerySelectorAll("tr[data-lead-id] .col-type .badge-cat").Select(b => b.TextContent.Trim()).ToList();
        Assert.Equal(
            new[] { "Sıcak", "Sıcak", "Sıcak", "Ilık", "Ilık", "Ilık", "Potansiyel", "Potansiyel", "Soğuk", "Soğuk", "Soğuk", "Hedef dışı" },
            categories);

        Assert.NotNull(doc.QuerySelector(".results-bar .badge-demo"));
        Assert.All(doc.QuerySelectorAll("tr[data-lead-id]"), row =>
        {
            Assert.Contains("(örnek)", row.QuerySelector(".lead-sub")!.TextContent, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(row.QuerySelector(".score-cell__conf")?.TextContent), "Güven düzeyi satırda görünmeli");
            Assert.False(string.IsNullOrWhiteSpace(row.QuerySelector(".signal")?.TextContent));
        });
    }

    [Fact]
    public async Task Rows_link_to_a_selectable_url_that_survives_without_javascript()
    {
        var doc = await Client().GetDocumentAsync(Leads + "?sort=score_asc&category=Cold");

        var row = doc.QuerySelector($"tr[data-lead-id='{DemoIds.Lead(9)}']")!;
        var link = row.QuerySelector("a.lead-name")!.GetAttribute("href")!;

        Assert.Contains("category=Cold", link, StringComparison.Ordinal);
        Assert.Contains("sort=score_asc", link, StringComparison.Ordinal);
        Assert.Contains($"selected={DemoIds.Lead(9)}", link, StringComparison.Ordinal);
        Assert.EndsWith("#lead-detail", link, StringComparison.Ordinal);
        Assert.Equal($"{Leads}/{DemoIds.Lead(9)}/detail", row.GetAttribute("data-detail-url"));
    }

    [Fact]
    public async Task Selected_query_parameter_drives_the_detail_panel_and_a_foreign_id_falls_back_to_the_first_row()
    {
        var doc = await Client().GetDocumentAsync(Leads + $"?selected={DemoIds.Lead(4)}");
        Assert.Equal("demo_kart_kasifi", doc.QuerySelector("#lead-detail [data-detail-heading]")!.TextContent.Trim());
        Assert.Equal(DemoIds.Lead(4), doc.QuerySelector("tr.is-selected")!.GetAttribute("data-lead-id"));

        var fallback = await Client().GetDocumentAsync(Leads + $"?selected={DemoIds.Unknown}");
        Assert.Equal(DemoIds.Lead(1), fallback.QuerySelector("tr.is-selected")!.GetAttribute("data-lead-id"));
    }

    [Fact]
    public async Task Detail_panel_shows_backend_breakdown_reasons_missing_data_evidence_and_provenance()
    {
        var doc = await Client().GetDocumentAsync(Leads);
        var panel = doc.QuerySelector("#lead-detail")!;
        var text = Flat(panel.TextContent);

        Assert.Contains("Neden bu skoru aldı?", text, StringComparison.Ordinal);
        Assert.Contains("Eksik bilgiler", text, StringComparison.Ordinal);
        Assert.Contains("Gelir / bütçe aralığı", text, StringComparison.Ordinal);
        Assert.Contains("Güven düzeyi: Yüksek", text, StringComparison.Ordinal);
        Assert.Contains("Analiz özeti", text, StringComparison.Ordinal);
        Assert.Contains("Yakın tarihli seyahat planı olan", text, StringComparison.Ordinal);
        Assert.Contains("Toplam skor Backend tarafından hesaplanır", text, StringComparison.Ordinal);
        var scoreOwner = panel.QuerySelectorAll("dt").Single(term => term.TextContent.Trim() == "Skor sahibi");
        Assert.Equal("Backend", scoreOwner.NextElementSibling!.TextContent.Trim());
        Assert.Equal(9, panel.QuerySelectorAll(".breakdown li").Length);
        Assert.NotNull(panel.QuerySelector(".badge-demo"));
        Assert.Contains("deterministic-mock (DEMO)", text, StringComparison.Ordinal);
        Assert.Contains("b2c-v1", text, StringComparison.Ordinal);
        Assert.Contains("Gözlem: 28 Eyl 2026 09:10 UTC", text, StringComparison.Ordinal);
        Assert.Contains("kaynak bağlantısı yok", text, StringComparison.Ordinal);       // bağlantı uydurulmaz
        Assert.Null(panel.QuerySelector("a[href^='http'], a[href^='javascript']"));
        Assert.Contains("Karar verme yetkisi Kanıt yok", text, StringComparison.Ordinal);  // null metrik sıfır değil, "Kanıt yok"
        Assert.DoesNotContain("Karar verme yetkisi 0/100", text, StringComparison.Ordinal);

        var evidenceIds = panel.QuerySelectorAll("li[id^=evidence-]").Select(e => e.Id).ToHashSet();
        Assert.Equal(new[] { "evidence-ev-1", "evidence-ev-2" }, evidenceIds.Order());
        Assert.All(panel.QuerySelectorAll("a[href^='#evidence-']"), a =>
            Assert.Contains(a.GetAttribute("href")![1..], evidenceIds));
    }

    [Fact]
    public async Task Review_required_leads_are_filterable_and_flagged_in_list_and_detail()
    {
        var doc = await Client().GetDocumentAsync(Leads + $"?prefilterDecision=NeedsReview&selected={DemoIds.Lead(8)}");

        Assert.Equal(2, doc.QuerySelectorAll("tr[data-lead-id]").Length);
        Assert.All(doc.QuerySelectorAll("tr[data-lead-id]"), r => Assert.Contains("İncelenecek", r.TextContent, StringComparison.Ordinal));
        Assert.Contains("Konum bilgisi eksik", doc.QuerySelector("#lead-detail .notice-info")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("kampanyada toplam 12", Flat(doc.QuerySelector(".results-bar__count")!.TextContent), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Filter_form_reflects_the_current_query_with_stable_v1_names()
    {
        var url = Leads + "?minScore=40&maxScore=90&category=Hot&category=Warm&platform=IndustryForum&q=kart&prefilterDecision=NeedsReview&sort=name_asc";
        var doc = await Client().GetDocumentAsync(url);

        Assert.Equal("40", doc.QuerySelector("#minScore")!.GetAttribute("value"));
        Assert.Equal("90", doc.QuerySelector("#maxScore")!.GetAttribute("value"));
        Assert.Equal("kart", doc.QuerySelector("#q")!.GetAttribute("value"));
        Assert.Equal("200", doc.QuerySelector("#q")!.GetAttribute("maxlength"));
        Assert.True(doc.QuerySelector("#cat-Hot")!.HasAttribute("checked"));
        Assert.True(doc.QuerySelector("#cat-Warm")!.HasAttribute("checked"));
        Assert.False(doc.QuerySelector("#cat-Cold")!.HasAttribute("checked"));
        Assert.True(doc.QuerySelector("input[name=platform][value=IndustryForum]")!.HasAttribute("checked"));
        Assert.False(doc.QuerySelector("input[name=platform][value=Reddit]")!.HasAttribute("checked"));
        Assert.True(doc.QuerySelector("#prefilterDecision option[value=NeedsReview]")!.HasAttribute("selected"));
        Assert.True(doc.QuerySelector("#sort option[value=name_asc]")!.HasAttribute("selected"));
        Assert.Null(doc.QuerySelector("input[name=review]"));
        Assert.Contains(doc.QuerySelectorAll("a"), a => a.TextContent.Trim() == "Temizle");
    }

    [Fact]
    public async Task Facet_counts_describe_the_unfiltered_campaign_even_when_the_filter_matches_nothing()
    {
        var doc = await Client().GetDocumentAsync(Leads + "?q=bulunmayacak");

        var counts = doc.QuerySelectorAll("input[name=platform]").ToDictionary(
            input => input.GetAttribute("value")!,
            input => int.Parse(Regex.Match(input.NextElementSibling!.TextContent, @"\((\d+)\)").Groups[1].Value, CultureInfo.InvariantCulture));

        Assert.Equal(9, counts["Reddit"]);
        Assert.Equal(3, counts["IndustryForum"]);
        Assert.Contains("Sektör forumu (örnek)", doc.QuerySelector("input[name=platform][value=IndustryForum]")!.NextElementSibling!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sort_control_is_bound_to_the_filter_form_and_has_a_no_javascript_submit()
    {
        var doc = await Client().GetDocumentAsync(Leads);

        Assert.Equal("filters-form", doc.QuerySelector("#sort")!.GetAttribute("form"));
        Assert.True(doc.QuerySelector("#sort")!.HasAttribute("data-autosubmit"));
        Assert.Equal("filters-form", doc.QuerySelectorAll("button.no-js-only").Single().GetAttribute("form"));
    }

    [Fact]
    public async Task No_matches_and_no_data_states_explain_and_offer_a_way_out()
    {
        var none = await Client().GetDocumentAsync(Leads + "?q=zzzz");
        Assert.Contains("Filtrelere uyan aday yok", none.QuerySelector(".state")!.TextContent, StringComparison.Ordinal);
        Assert.Equal(Leads, none.QuerySelector(".state a")!.GetAttribute("href"));
        Assert.Empty(none.QuerySelectorAll("tr[data-lead-id]"));
        Assert.NotNull(none.QuerySelector("#filters-form"));

        var empty = await Client().GetDocumentAsync($"/campaigns/{DemoIds.B2BCampaign}/leads");
        Assert.Contains("henüz aday yok", empty.QuerySelector(".state")!.TextContent, StringComparison.Ordinal);
        Assert.EndsWith($"/campaigns/{DemoIds.B2BCampaign}/icp", empty.QuerySelector(".state a")!.GetAttribute("href"), StringComparison.Ordinal);

        // Filtreli ama aday da olmayan kampanya "eşleşme yok" değil "aday yok" der.
        var emptyFiltered = await Client().GetDocumentAsync($"/campaigns/{DemoIds.B2BCampaign}/leads?q=x");
        Assert.Contains("henüz aday yok", emptyFiltered.QuerySelector(".state")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Data_source_failure_renders_a_safe_error_state_with_503_and_a_reference()
    {
        var response = await Client().GetAsync(Leads + "?demoState=error");
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var state = doc.QuerySelector(".state--error")!;
        Assert.Equal("alert", state.GetAttribute("role"));
        Assert.Contains("Adaylar yüklenemedi", state.TextContent, StringComparison.Ordinal);
        Assert.Contains("Başvuru kodu:", state.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("DEMO:", doc.DocumentElement.TextContent, StringComparison.Ordinal);
        Assert.NotNull(doc.QuerySelector("#filters-form"));       // sayfa çerçevesi bozulmaz
    }

    [Fact]
    public async Task Detail_fragment_returns_only_the_panel_and_hides_missing_or_foreign_leads_behind_404()
    {
        var response = await Client().GetAsync($"{Leads}/{DemoIds.Lead(2)}/detail");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("<html", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("data-detail-heading", html, StringComparison.Ordinal);
        Assert.Contains("demo_butce_yeni", html, StringComparison.Ordinal);
        Assert.Contains(">87<", html, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.NotFound, (await Client().GetAsync($"{Leads}/{DemoIds.Unknown}/detail")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await Client().GetAsync($"/campaigns/{DemoIds.B2BCampaign}/leads/{DemoIds.Lead(1)}/detail")).StatusCode);
    }

    [Fact]
    public void Javascript_uses_static_loading_and_error_text_and_never_renders_a_response_body_as_an_error()
    {
        var script = File.ReadAllText(TestSupport.WebFile("wwwroot/js/lead-workspace.js"));

        Assert.Contains("Ayrıntılar yükleniyor", script, StringComparison.Ordinal);
        Assert.Contains("Ayrıntılar yüklenemedi", script, StringComparison.Ordinal);
        Assert.Contains("aria-busy", script, StringComparison.Ordinal);
        Assert.Contains("role", script, StringComparison.Ordinal);
        Assert.DoesNotContain("response.json", script, StringComparison.Ordinal);
        Assert.DoesNotContain("problem.detail", script, StringComparison.OrdinalIgnoreCase);
    }
}
