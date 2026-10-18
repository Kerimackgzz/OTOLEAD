using System.Net;
using LeadDiscovery.Tests.Frontend.Hosting;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Adapters.Demo;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Tests.Frontend;

/// <summary>
/// v1 §12 hata sözleşmesinin sayfa davranışı (13 numaralı kural: süreç içi adaptör, kendi API'ye HTTP yok):
/// 401 → giriş, 403 → erişim yok, 404 → bulunamadı (eksik ve yabancı AYNI), 400 → alanlara bağlı hata, 409 → düzenlemeler korunur.
/// Kimlik doğrulama gerçek çerez işleyicisiyle (Identity ile aynı yönlendirme yolları) kurulur.
/// </summary>
public sealed class ContractProblemPagesTests
{
    private const string B2BIcp = $"/campaigns/{DemoIds.B2BCampaign}/icp";

    private sealed record Rig(FrontendTestHost Host, HttpClient Client, TestWorkspaceSource Source, DemoWorkspaceDataSource Demo) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Host.DisposeAsync();
        }
    }

    private static async Task<Rig> StartAsync()
    {
        var demo = TestSupport.NewDemoSource();
        var source = new TestWorkspaceSource(demo);
        var host = await FrontendTestHost.StartAsync(
            services =>
            {
                services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                    .AddCookie(options =>
                    {
                        options.LoginPath = "/account/login";            // ApiAwareCookieRedirects ile aynı yollar
                        options.AccessDeniedPath = "/account/access-denied";
                    });
                services.AddWorkspaceDataSource(_ => source);
                services.AddLeadWorkspace();
            },
            app => app.UseAuthentication());

        return new Rig(host, host.CreateClient(), source, demo);
    }

    private static string Version(AngleSharp.Dom.IDocument doc) => doc.QuerySelector("input[type=hidden][name=ProposalVersion]")!.GetAttribute("value")!;

    // ---- 401 / 403 ----

    [Fact]
    public async Task Unauthorized_on_a_page_redirects_to_login_with_the_return_url()
    {
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.GetCampaignsAsync)] = new ContractProblemException(ProblemKind.Unauthorized, traceId: "00-x");

        var response = await rig.Client.GetAsync(new Uri("/campaigns", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.Equal("/account/login", location.AbsolutePath);
        Assert.Equal("?ReturnUrl=%2Fcampaigns", location.Query);
    }

    [Fact]
    public async Task Unauthorized_while_approving_also_goes_to_login_instead_of_showing_a_form_error()
    {
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.ApproveIcpAsync)] = new ContractProblemException(ProblemKind.Unauthorized);

        var response = await rig.Client.PostFormAsync(B2BIcp, B2BIcp, new()
        {
            ["ProposalId"] = DemoIds.B2BProposal,
            ["ProposalVersion"] = "pv_demo0001",
            ["Industries"] = "SaaS"
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/login", response.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task Forbidden_redirects_to_access_denied()
    {
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.GetCampaignAsync)] = new ContractProblemException(ProblemKind.Forbidden);

        var response = await rig.Client.GetAsync(new Uri(B2BIcp, UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/access-denied", response.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task Lead_page_preserves_cookie_401_and_403_navigation_without_showing_problem_detail()
    {
        await using var unauthorized = await StartAsync();
        unauthorized.Source.Faults[nameof(IWorkspaceDataSource.GetCampaignAsync)] = new ContractProblemException(ProblemKind.Unauthorized, traceId: "raw-secret");
        var challenge = await unauthorized.Client.GetAsync($"/campaigns/{DemoIds.FintechCampaign}/leads");

        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        Assert.Equal("/account/login", challenge.Headers.Location!.AbsolutePath);
        Assert.DoesNotContain("raw-secret", challenge.Headers.Location.OriginalString, StringComparison.Ordinal);

        await using var forbidden = await StartAsync();
        forbidden.Source.Faults[nameof(IWorkspaceDataSource.GetLeadAsync)] = new ContractProblemException(ProblemKind.Forbidden, traceId: "raw-secret");
        var denied = await forbidden.Client.GetAsync($"/campaigns/{DemoIds.FintechCampaign}/leads/{DemoIds.Lead(1)}/detail");

        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.DoesNotContain("raw-secret", await denied.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    // ---- 404 ----

    [Fact]
    public async Task A_missing_campaign_and_another_tenants_campaign_render_the_same_404_page()
    {
        await using var missing = await StartAsync();
        await using var foreign = await StartAsync();
        // "Yabancı" kayıt: kaynak, var olan bir kampanya için 404 problemi döner (v1: kiracı kaydı sızdırılmaz).
        foreign.Source.Faults[nameof(IWorkspaceDataSource.GetCampaignAsync)] = new ContractProblemException(ProblemKind.NotFound, traceId: "00-başka");

        var unknownResponse = await missing.Client.GetAsync(new Uri($"/campaigns/{DemoIds.Unknown}/icp", UriKind.Relative));
        var foreignResponse = await foreign.Client.GetAsync(new Uri(B2BIcp, UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, unknownResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignResponse.StatusCode);
        var unknownHtml = await unknownResponse.Content.ReadAsStringAsync();
        Assert.Equal(StripToken(unknownHtml), StripToken(await foreignResponse.Content.ReadAsStringAsync()));
        Assert.DoesNotContain("00-başka", unknownHtml, StringComparison.Ordinal);
        Assert.Contains("bulunamadı", (await HtmlClient.ParseHtmlAsync(unknownHtml)).QuerySelector("h1")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_not_found_problem_thrown_by_an_unhandled_action_still_gives_the_404_page_via_the_filter()
    {
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.GetCampaignsAsync)] = new ContractProblemException(ProblemKind.NotFound);

        var response = await rig.Client.GetAsync(new Uri("/campaigns", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("bulunamadı", (await HtmlClient.ParseAsync(response)).QuerySelector("h1")!.TextContent, StringComparison.Ordinal);
    }

    // ---- 409 ----

    [Fact]
    public async Task A_409_conflict_keeps_the_users_edits_warns_and_refreshes_the_version_until_the_retry_succeeds()
    {
        await using var rig = await StartAsync();
        var page = await rig.Client.GetDocumentAsync(B2BIcp);
        var staleVersion = Version(page);

        rig.Demo.SimulateProposalChange(DemoIds.B2BCampaign);       // başka bir istemci öneriyi değiştirdi

        var response = await rig.Client.PostFormAsync(B2BIcp, B2BIcp, new()
        {
            ["ProposalId"] = DemoIds.B2BProposal,
            ["ProposalVersion"] = staleVersion,
            ["Industries"] = "Kendi sektörüm",
            ["NegativeKeywords"] = "kendi kelimem"
        });
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var warning = doc.QuerySelector("#proposal-changed")!;
        Assert.Equal("alert", warning.GetAttribute("role"));
        Assert.Contains("Öneri siz düzenlerken güncellendi", warning.TextContent, StringComparison.Ordinal);
        Assert.Contains("Düzenlemeleriniz korundu", warning.TextContent, StringComparison.Ordinal);
        Assert.Equal("Kendi sektörüm", doc.QuerySelector("#Industries")!.TextContent.Trim());               // düzenleme korundu
        Assert.Equal("kendi kelimem", doc.QuerySelector("#NegativeKeywords")!.TextContent.Trim());
        var freshVersion = Version(doc);
        Assert.NotEqual(staleVersion, freshVersion);                                                         // sürüm yenilendi (eski gönderilmez)
        Assert.Equal("Proposed", (await rig.Demo.GetCampaignAsync(DemoIds.B2BCampaign)).IcpStatus);         // hiçbir şey onaylanmadı
        Assert.Null(doc.QuerySelector(".validation-summary-errors li"));

        // Kullanıcı gözden geçirip güncel sürümle yeniden onaylar: düzenlemesi kayıtlı olur.
        var retry = await rig.Client.PostFormAsync(B2BIcp, B2BIcp, new()
        {
            ["ProposalId"] = DemoIds.B2BProposal,
            ["ProposalVersion"] = freshVersion,
            ["Industries"] = "Kendi sektörüm",
            ["NegativeKeywords"] = "kendi kelimem"
        });
        Assert.Equal(HttpStatusCode.Redirect, retry.StatusCode);
        var approved = (await rig.Demo.GetCurrentIcpAsync(DemoIds.B2BCampaign)).AsApproved()!;
        Assert.Equal(new[] { "Kendi sektörüm" }, approved.Profile.Industries);
    }

    // ---- 400 ----

    [Fact]
    public async Task A_400_binds_server_errors_to_form_fields_in_turkish_and_never_shows_server_english()
    {
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.ApproveIcpAsync)] = new ContractProblemException(
            ProblemKind.Validation,
            new Dictionary<string, string[]>
            {
                ["profile.negativeKeywords"] = ["profile.negativeKeywords is required; use an empty array for an intentional empty value."],
                ["profile.needSignals"] = ["profile.needSignals is required; use an empty array for an intentional empty value."]
            },
            "00-7f15c5b2f7aa4ed4b99bc95a2d77f34f-66bc5d66ed1841a0-01");

        var response = await rig.Client.PostFormAsync(B2BIcp, B2BIcp, new()
        {
            ["ProposalId"] = DemoIds.B2BProposal,
            ["ProposalVersion"] = "pv_demo0001",
            ["Industries"] = "Korunan sektör"
        });
        var html = await response.Content.ReadAsStringAsync();
        var doc = await HtmlClient.ParseHtmlAsync(html);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = doc.QuerySelector(".validation-summary-errors")!.TextContent;
        Assert.Contains("Negatif anahtar kelimeler:", summary, StringComparison.Ordinal);
        Assert.Contains("İhtiyaç sinyalleri:", summary, StringComparison.Ordinal);
        Assert.Contains("Başvuru kodu: 00-7f15c5b2f7aa4ed4b99bc95a2d77f34f-66bc5d66ed1841a0-01", summary, StringComparison.Ordinal);
        Assert.Contains("input-validation-error", doc.QuerySelector("#NegativeKeywords")!.ClassName, StringComparison.Ordinal);
        Assert.Contains("input-validation-error", doc.QuerySelector("#NeedSignals")!.ClassName, StringComparison.Ordinal);
        Assert.DoesNotContain("is required", html, StringComparison.Ordinal);
        Assert.Equal("Korunan sektör", doc.QuerySelector("#Industries")!.TextContent.Trim());
    }

    [Fact]
    public async Task A_product_400_marks_the_offending_field_and_keeps_the_input()
    {
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.CreateProductAsync)] = new ContractProblemException(
            ProblemKind.Validation, new Dictionary<string, string[]> { ["salesModel"] = ["salesModel must be B2B or B2C."] });

        var response = await rig.Client.PostFormAsync("/campaigns/new", "/campaigns/new", new()
        {
            ["Name"] = "Sunucunun reddettiği",
            ["Description"] = "Açıklama",
            ["SalesModel"] = "B2B"
        });
        var doc = await HtmlClient.ParseAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Satış modeli:", doc.QuerySelector(".validation-summary-errors")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("Sunucunun reddettiği", doc.QuerySelector("#Name")!.GetAttribute("value"));
        Assert.Empty(await RowsContaining(rig.Client, "Sunucunun reddettiği"));                 // hiçbir şey oluşmadı
    }

    // ---- isMock yalnızca sözleşmedeki kaynaktan ----

    [Fact]
    public async Task The_mock_badge_comes_only_from_contract_provenance_never_from_user_input()
    {
        await using var rig = await StartAsync();

        var edit = await rig.Client.GetDocumentAsync($"/campaigns/{DemoIds.FintechCampaign}/edit");
        var icp = await rig.Client.GetDocumentAsync($"/campaigns/{DemoIds.FintechCampaign}/icp");
        var list = await rig.Client.GetDocumentAsync("/campaigns");

        Assert.Empty(edit.QuerySelectorAll("main .badge-demo"));       // Product: isMock yok
        Assert.NotNull(icp.QuerySelector(".campaign-head__title .badge-demo"));      // kampanya containsMockData
        Assert.NotNull(icp.QuerySelector(".icp-aside .badge-demo"));                 // ICP önerisi isMock
        Assert.NotNull(list.QuerySelector("tbody .badge-demo"));
    }

    private static async Task<List<string>> RowsContaining(HttpClient client, string text) =>
        (await client.GetDocumentAsync("/campaigns")).QuerySelectorAll("tbody tr")
            .Where(r => r.TextContent.Contains(text, StringComparison.Ordinal)).Select(r => r.TextContent).ToList();

    /// <summary>Anti-forgery belirteci her yanıtta farklıdır; karşılaştırmada yok sayılır.</summary>
    private static string StripToken(string html) =>
        System.Text.RegularExpressions.Regex.Replace(html, "(__RequestVerificationToken\" type=\"hidden\" value=\")[^\"]*", "$1");
}
