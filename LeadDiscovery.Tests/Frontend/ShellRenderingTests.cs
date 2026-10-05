using System.Net;
using LeadDiscovery.Tests.Frontend.Hosting;
using LeadDiscovery.Web.ViewModels.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LeadDiscovery.Tests.Frontend;

/// <summary>Kabuk (layout, tema, ortak bileşenler) — veri adaptörü olmadan, yalnızca hata/bulunamadı sayfalarıyla sınanır.</summary>
public sealed class ShellRenderingTests : IClassFixture<FrontendHostFixture>
{
    private readonly FrontendHostFixture _fixture;

    public ShellRenderingTests(FrontendHostFixture fixture) => _fixture = fixture;

    private HttpClient Client() => _fixture.CreateClient();

    public static TheoryData<string, HttpStatusCode> Pages() => new()
    {
        { "/error", HttpStatusCode.OK },
        { "/error/404", HttpStatusCode.NotFound },
        { "/hic/boyle/bir/sayfa", HttpStatusCode.NotFound }
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Shell_pages_pass_the_accessibility_and_structure_audit(string url, HttpStatusCode status)
    {
        PageAudit.AssertAll(await Client().GetDocumentAsync(url, status), url);
    }

    [Fact]
    public async Task Layout_loads_the_design_system_in_order_and_defers_scripts()
    {
        var doc = await Client().GetDocumentAsync("/error");

        var head = doc.Head!;
        var themeScript = head.QuerySelector("script[src$='/js/theme.js']");
        Assert.NotNull(themeScript);
        Assert.False(themeScript.HasAttribute("defer"));    // boyamadan önce çalışmalı (tema titremesi olmasın)

        var styles = head.QuerySelectorAll("link[rel=stylesheet]").Select(l => l.GetAttribute("href")!).ToList();
        Assert.Contains(styles, h => h.Contains("bootstrap.min.css", StringComparison.Ordinal));
        var tokens = styles.FindIndex(h => h.Contains("/css/tokens.css", StringComparison.Ordinal));
        var baseCss = styles.FindIndex(h => h.Contains("/css/base.css", StringComparison.Ordinal));
        var components = styles.FindIndex(h => h.Contains("/css/components.css", StringComparison.Ordinal));
        Assert.True(tokens >= 0 && tokens < baseCss && baseCss < components, "tokens → base → components sırası bozuk");
        Assert.DoesNotContain(styles, h => h.Contains("/css/campaigns.css", StringComparison.Ordinal) || h.Contains("/css/leads.css", StringComparison.Ordinal));

        Assert.True(doc.QuerySelector("script[src$='/js/app.js']")!.HasAttribute("defer"));
    }

    [Fact]
    public async Task Theme_switch_offers_system_light_and_dark_but_only_with_javascript()
    {
        var doc = await Client().GetDocumentAsync("/error");

        var group = doc.QuerySelector("fieldset.theme-switch")!;
        Assert.Contains("js-only", group.ClassName, StringComparison.Ordinal);       // JS yokken gösterilmez (işlevsiz kontrol olmaz)
        Assert.Equal(new[] { "system", "light", "dark" }, group.QuerySelectorAll("input[type=radio][name=theme]").Select(i => i.GetAttribute("value")));
        Assert.Equal(new[] { "Sistem", "Açık", "Koyu" }, group.QuerySelectorAll("label").Select(l => l.TextContent.Trim()));
        Assert.NotNull(group.QuerySelector("legend.visually-hidden"));
    }

    [Fact]
    public async Task Mobile_menu_button_is_wired_to_the_menu_panel()
    {
        var doc = await Client().GetDocumentAsync("/error");

        var button = doc.QuerySelector("button[data-toggle]")!;
        Assert.NotNull(doc.GetElementById(button.GetAttribute("data-toggle")!));
        Assert.Contains("Menü", button.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Navigation_links_exist_only_for_routes_that_exist()
    {
        var doc = await Client().GetDocumentAsync("/error");

        var links = doc.QuerySelectorAll("header .app-nav a").ToDictionary(a => a.TextContent.Trim(), a => a.GetAttribute("href"));
        Assert.Equal("/campaigns", links["Kampanyalar"]);
        Assert.Equal("/campaigns/new", links["Yeni kampanya"]);
    }

    [Fact]
    public async Task Demo_banner_is_shown_by_default_until_a_real_source_says_otherwise()
    {
        var doc = await Client().GetDocumentAsync("/error");

        Assert.NotNull(doc.QuerySelector("section.demo-banner"));
        Assert.Contains("DEMO sürümü", doc.QuerySelector("footer")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Demo_banner_disappears_when_the_mode_says_the_data_is_live()
    {
        await using var live = await FrontendTestHost.StartAsync(services =>
        {
            services.RemoveAll<IDemoMode>();
            services.AddSingleton<IDemoMode>(new LiveMode());
        });
        using var client = live.CreateClient();

        var doc = await client.GetDocumentAsync("/error");

        Assert.Null(doc.QuerySelector(".demo-banner"));
        Assert.Contains("Canlı veri", doc.QuerySelector("footer")!.TextContent, StringComparison.Ordinal);
    }

    private sealed class LiveMode : IDemoMode
    {
        public bool IsDemo => false;
    }

    [Fact]
    public async Task Error_page_gives_a_reference_code_and_a_way_out()
    {
        var doc = await Client().GetDocumentAsync("/error");

        var state = doc.QuerySelector("main .state--error")!;
        Assert.Equal("alert", state.GetAttribute("role"));
        Assert.Contains("Bir sorun oluştu", doc.QuerySelector("h1")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("Başvuru kodu:", state.TextContent, StringComparison.Ordinal);
        Assert.NotNull(state.QuerySelector("a[href='/campaigns']"));
    }

    [Fact]
    public async Task Not_found_page_is_a_404_with_a_link_back()
    {
        var response = await Client().GetAsync(new Uri("/hic/boyle/bir/sayfa", UriKind.Relative));
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("bulunamadı", doc.QuerySelector("h1")!.TextContent, StringComparison.Ordinal);
        Assert.NotNull(doc.QuerySelector("main a[href='/campaigns']"));
    }
}
