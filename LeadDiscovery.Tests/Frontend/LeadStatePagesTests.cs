using System.Net;
using System.Text.RegularExpressions;
using LeadDiscovery.Tests.Frontend.Hosting;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Adapters.Demo;
using LeadDiscovery.Web.ViewModels.Leads;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Tests.Frontend;

/// <summary>
/// Lead ekranının hata, yetki, tutarsız yanıt ve değiştirilmiş-fixture durumları. Kaynak her testte kendi sarmalayıcısıyla kurulur
/// (hata enjekte eder, aday ayrıntısını bozar); kullanıcıya yalnızca sabit Türkçe metin ve başvuru kodu gösterilmelidir.
/// </summary>
public sealed class LeadStatePagesTests
{
    private const string Secret = "GIZLI-SUNUCU-AYRINTISI-stack-trace";

    private static readonly string Leads = $"/campaigns/{DemoIds.FintechCampaign}/leads";

    private sealed record Rig(FrontendTestHost Host, HttpClient Client, TestWorkspaceSource Source) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Host.DisposeAsync();
        }
    }

    private static async Task<Rig> StartAsync(DemoWorkspaceDataSource? demo = null)
    {
        var source = new TestWorkspaceSource(demo ?? TestSupport.NewDemoSource());
        var host = await FrontendTestHost.StartAsync(
            services =>
            {
                services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                    .AddCookie(options =>
                    {
                        options.LoginPath = "/account/login";
                        options.AccessDeniedPath = "/account/access-denied";
                    });
                services.AddWorkspaceDataSource(_ => source);
                services.AddLeadWorkspace();
            },
            app => app.UseAuthentication());
        return new Rig(host, host.CreateClient(), source);
    }

    private static string Flat(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    /// <summary>HTML'i çözülmüş görünür metin (Razor/HtmlEncoder Türkçe karakterleri sayısal varlık olarak yazar).</summary>
    private static async Task<string> VisibleTextAsync(string html) => Flat((await HtmlClient.ParseHtmlAsync(html)).Body!.TextContent);

    // ---- 401 / 403 / 404 ----

    [Fact]
    public async Task Unauthorized_redirects_the_page_to_login_and_forbidden_to_access_denied()
    {
        await using var rig = await StartAsync();

        rig.Source.Faults[nameof(IWorkspaceDataSource.GetLeadsAsync)] = new ContractProblemException(ProblemKind.Unauthorized, traceId: "00-gizli");
        var unauthorized = await rig.Client.GetAsync(Leads);
        Assert.Equal(HttpStatusCode.Redirect, unauthorized.StatusCode);
        Assert.Equal("/account/login", unauthorized.Headers.Location!.AbsolutePath);

        rig.Source.Faults[nameof(IWorkspaceDataSource.GetLeadsAsync)] = new ContractProblemException(ProblemKind.Forbidden);
        var forbidden = await rig.Client.GetAsync(Leads);
        Assert.Equal(HttpStatusCode.Redirect, forbidden.StatusCode);
        Assert.Equal("/account/access-denied", forbidden.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task Missing_and_foreign_campaigns_render_the_same_404_page_without_the_trace_id()
    {
        await using var missing = await StartAsync();
        await using var foreign = await StartAsync();
        foreign.Source.Faults[nameof(IWorkspaceDataSource.GetCampaignAsync)] = new ContractProblemException(ProblemKind.NotFound, traceId: "00-baska-kiraci");

        var unknown = await missing.Client.GetAsync($"/campaigns/{DemoIds.Unknown}/leads");
        var other = await foreign.Client.GetAsync(Leads);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        var otherHtml = await other.Content.ReadAsStringAsync();
        Assert.DoesNotContain("00-baska-kiraci", otherHtml, StringComparison.Ordinal);
        Assert.Equal(StripToken(await unknown.Content.ReadAsStringAsync()), StripToken(otherHtml));
    }

    [Fact]
    public async Task A_404_for_the_lead_list_after_the_campaign_resolved_still_gives_the_404_page()
    {
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.GetLeadsAsync)] = new ContractProblemException(ProblemKind.NotFound);

        var response = await rig.Client.GetAsync(Leads);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("bulunamadı", (await HtmlClient.ParseAsync(response)).QuerySelector("h1")!.TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ProblemKind.Unauthorized, HttpStatusCode.Unauthorized, LeadProblemMessages.Unauthorized)]
    [InlineData(ProblemKind.Forbidden, HttpStatusCode.Forbidden, LeadProblemMessages.Forbidden)]
    [InlineData(ProblemKind.Validation, HttpStatusCode.BadRequest, LeadProblemMessages.Invalid)]
    [InlineData(ProblemKind.IcpVersionConflict, HttpStatusCode.Conflict, LeadProblemMessages.Conflict)]
    public async Task Detail_fragment_maps_problems_to_status_codes_and_fixed_turkish_text(ProblemKind kind, HttpStatusCode status, string message)
    {
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.GetLeadAsync)] = new ContractProblemException(
            kind, new Dictionary<string, string[]> { ["leadId"] = [Secret] }, traceId: Secret);

        var response = await rig.Client.GetAsync($"{Leads}/{DemoIds.Lead(1)}/detail");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(status, response.StatusCode);                  // yönlendirme yok: fetch giriş sayfasını panele basmaz
        Assert.Contains(message, await VisibleTextAsync(body), StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, body, StringComparison.Ordinal);
        Assert.Contains("role=\"alert\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Detail_fragment_hides_server_failures_behind_a_503_with_fixed_text()
    {
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.GetLeadAsync)] = new DataSourceUnavailableException(Secret, new InvalidOperationException(Secret));

        var response = await rig.Client.GetAsync($"{Leads}/{DemoIds.Lead(1)}/detail");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains(LeadProblemMessages.Unavailable, await VisibleTextAsync(body), StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, body, StringComparison.Ordinal);
    }

    // ---- 5xx / doğrulama: ham sunucu metni asla gösterilmez ----

    [Fact]
    public async Task List_failure_shows_a_fixed_message_and_reference_and_never_the_raw_server_text()
    {
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.GetLeadsAsync)] = new DataSourceUnavailableException(Secret);

        var response = await rig.Client.GetAsync(Leads);
        var html = await response.Content.ReadAsStringAsync();
        var doc = await HtmlClient.ParseHtmlAsync(html);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain(Secret, html, StringComparison.Ordinal);
        var state = doc.QuerySelector(".state--error")!;
        Assert.Equal("alert", state.GetAttribute("role"));
        Assert.Contains(LeadProblemMessages.Unavailable, state.TextContent, StringComparison.Ordinal);
        Assert.Matches(@"Başvuru kodu: \S+", Flat(state.TextContent));
        PageAudit.AssertAll(doc, Leads);
        PageAudit.AssertDemoDisclosed(doc);
    }

    [Fact]
    public async Task A_validation_problem_from_the_list_never_echoes_the_error_text()
    {
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.GetLeadsAsync)] = new ContractProblemException(
            ProblemKind.Validation, new Dictionary<string, string[]> { ["q"] = [Secret] }, traceId: "00-izlenebilir");

        var response = await rig.Client.GetAsync(Leads + "?q=kart");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain(Secret, html, StringComparison.Ordinal);
        Assert.Contains(LeadProblemMessages.Invalid, await VisibleTextAsync(html), StringComparison.Ordinal);
        Assert.Contains("00-izlenebilir", html, StringComparison.Ordinal);       // başvuru kodu olarak gösterilir
    }

    [Fact]
    public async Task A_failing_detail_keeps_the_list_and_shows_a_safe_message_in_the_panel()
    {
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.GetLeadAsync)] = new DataSourceUnavailableException(Secret);

        var response = await rig.Client.GetAsync(Leads);
        var html = await response.Content.ReadAsStringAsync();
        var doc = await HtmlClient.ParseHtmlAsync(html);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(12, doc.QuerySelectorAll("tr[data-lead-id]").Length);
        Assert.Contains(LeadProblemMessages.DetailUnavailable, doc.QuerySelector("#lead-detail [role=alert]")!.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_inconsistent_evidence_reference_is_rejected_instead_of_rendering_dangling_links()
    {
        await using var rig = await StartAsync();
        rig.Source.LeadDetailTransform = detail => detail with
        {
            Analysis = detail.Analysis! with
            {
                Metrics = [detail.Analysis!.Metrics[0] with { EvidenceIds = ["ev-yok"] }, .. detail.Analysis!.Metrics.Skip(1)]
            }
        };

        var page = await rig.Client.GetAsync(Leads);
        var fragment = await rig.Client.GetAsync($"{Leads}/{DemoIds.Lead(1)}/detail");

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains(LeadProblemMessages.DetailUnavailable, await VisibleTextAsync(await page.Content.ReadAsStringAsync()), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, fragment.StatusCode);
        Assert.DoesNotContain("ev-yok", await fragment.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    // ---- Güvenli bağlantılar ----

    [Fact]
    public async Task Only_absolute_http_and_https_source_links_become_anchors()
    {
        await using var rig = await StartAsync();
        rig.Source.LeadDetailTransform = detail => detail with
        {
            Candidate = detail.Candidate with { SourceUrl = "https://user:password@example.org/profile" },
            Analysis = detail.Analysis! with
            {
                Evidence =
                [
                    detail.Analysis!.Evidence[0] with { SourceUrl = "https://token@example.org/evidence" },
                    detail.Analysis!.Evidence[1] with { SourceUrl = "https://example.org/kanit?a=1&b=2" }
                ]
            }
        };

        var html = await (await rig.Client.GetAsync($"{Leads}/{DemoIds.Lead(1)}/detail")).Content.ReadAsStringAsync();
        var doc = await HtmlClient.ParseHtmlAsync(html);

        Assert.DoesNotContain("user:password", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token@", html, StringComparison.OrdinalIgnoreCase);
        var external = doc.QuerySelectorAll("a[href^='http']").Single();
        Assert.Equal("https://example.org/kanit?a=1&b=2", external.GetAttribute("href"));
        Assert.Equal("noopener noreferrer", external.GetAttribute("rel"));
        Assert.Equal("_blank", external.GetAttribute("target"));
    }

    // ---- Puansız aday: null metrik "kanıt yok" demektir, sıfır değildir ----

    [Fact]
    public async Task An_unscored_lead_says_so_in_text_in_the_list_and_the_detail_and_is_not_shown_as_zero()
    {
        var demo = TestSupport.NewDemoSourceWith(root => TestSupport.MakeUnscored(root, 12));
        await using var rig = await StartAsync(demo);

        var doc = await rig.Client.GetDocumentAsync($"{Leads}?selected={DemoIds.Lead(12)}");
        var row = doc.QuerySelector($"tr[data-lead-id='{DemoIds.Lead(12)}']")!;
        var cell = row.QuerySelector(".score-cell")!;

        Assert.Contains("Skor yok", cell.TextContent, StringComparison.Ordinal);
        Assert.Null(cell.QuerySelector(".meter"));                                   // sıfır uzunlukta çubuk bile çizilmez
        Assert.DoesNotContain("0", Regex.Replace(cell.QuerySelector(".score-num")!.TextContent, @"\s", string.Empty), StringComparison.Ordinal);
        Assert.Contains("Puanlanamadı", row.QuerySelector(".col-type")!.TextContent, StringComparison.Ordinal);

        var panel = Flat(doc.QuerySelector("#lead-detail")!.TextContent);
        Assert.Contains("Skor yok", panel, StringComparison.Ordinal);
        Assert.Contains("Puanlanamadı", panel, StringComparison.Ordinal);
        Assert.Contains("Kanıt yok", panel, StringComparison.Ordinal);
        Assert.Equal(9, doc.QuerySelectorAll("#lead-detail .breakdown li").Length);
        Assert.Empty(doc.QuerySelectorAll("#lead-detail .breakdown .meter"));        // ham puanı olmayan ölçüt çubuksuz
        PageAudit.AssertAll(doc, Leads);
    }

    [Fact]
    public async Task A_lead_without_analysis_shows_the_not_analysed_state_and_never_a_zero()
    {
        var demo = TestSupport.NewDemoSourceWith(root => TestSupport.MakeUnanalysed(root, 12));
        await using var rig = await StartAsync(demo);

        var doc = await rig.Client.GetDocumentAsync($"{Leads}?selected={DemoIds.Lead(12)}");
        var row = doc.QuerySelector($"tr[data-lead-id='{DemoIds.Lead(12)}']")!;
        var cell = row.QuerySelector(".score-cell")!;

        Assert.Contains("Analiz yok", cell.TextContent, StringComparison.Ordinal);
        Assert.Null(cell.QuerySelector(".meter"));
        Assert.DoesNotContain("0", Regex.Replace(cell.QuerySelector(".score-num")!.TextContent, @"\s", string.Empty), StringComparison.Ordinal);
        Assert.Contains("Analiz edilmedi", row.QuerySelector(".col-type")!.TextContent, StringComparison.Ordinal);

        var panel = Flat(doc.QuerySelector("#lead-detail")!.TextContent);
        Assert.Contains("Henüz analiz edilmedi", panel, StringComparison.Ordinal);
        Assert.Contains("Skor sıfır değildir, hesaplanmamıştır", panel, StringComparison.Ordinal);
        Assert.Empty(doc.QuerySelectorAll("#lead-detail .breakdown li"));
        Assert.Empty(doc.QuerySelectorAll("#lead-detail li[id^=evidence-]"));
        Assert.DoesNotContain("Güven düzeyi", panel, StringComparison.Ordinal);
        PageAudit.AssertAll(doc, Leads);

        var fragment = await rig.Client.GetAsync($"{Leads}/{DemoIds.Lead(12)}/detail");
        Assert.Equal(HttpStatusCode.OK, fragment.StatusCode);
        Assert.Contains("Henüz analiz edilmedi", await VisibleTextAsync(await fragment.Content.ReadAsStringAsync()), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Lead_excluded_by_the_prefilter_says_it_was_not_sent_to_analysis_instead_of_not_yet()
    {
        var demo = TestSupport.NewDemoSourceWith(root =>
        {
            TestSupport.MakeUnanalysed(root, 12);
            var detail = root["leads"]![0]!["items"]!.AsArray().Single(item => (string?)item!["leadId"] == DemoIds.Lead(12))!["detail"]!;
            detail["prefilter"] = new System.Text.Json.Nodes.JsonObject { ["decision"] = "Excluded", ["reviewReason"] = null };
        });
        await using var rig = await StartAsync(demo);

        var doc = await rig.Client.GetDocumentAsync($"{Leads}?selected={DemoIds.Lead(12)}");
        var panel = Flat(doc.QuerySelector("#lead-detail")!.TextContent);

        Assert.Contains("Ön filtrede elendi", panel, StringComparison.Ordinal);
        Assert.Contains("yapay zekâ analizine gönderilmedi", panel, StringComparison.Ordinal);
        Assert.Contains("Skor sıfır değildir, hesaplanmamıştır", panel, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Henüz analiz edilmedi", panel, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_score_filter_does_not_match_unscored_leads_but_the_unfiltered_total_still_counts_them()
    {
        var demo = TestSupport.NewDemoSourceWith(root => TestSupport.MakeUnscored(root, 12));
        await using var rig = await StartAsync(demo);

        var all = await rig.Client.GetDocumentAsync(Leads);
        var ranged = await rig.Client.GetDocumentAsync(Leads + "?minScore=0");

        Assert.Equal(12, all.QuerySelectorAll("tr[data-lead-id]").Length);
        Assert.Equal(11, ranged.QuerySelectorAll("tr[data-lead-id]").Length);
        Assert.Null(ranged.QuerySelector($"tr[data-lead-id='{DemoIds.Lead(12)}']"));
        Assert.Contains("kampanyada toplam 12", Flat(ranged.QuerySelector(".results-bar__count")!.TextContent), StringComparison.Ordinal);
    }

    // ---- Sayfalama ----

    [Fact]
    public async Task Pagination_links_keep_filters_and_sort_and_an_out_of_range_page_falls_back_to_the_last_page()
    {
        var demo = TestSupport.NewDemoSourceWith(root => TestSupport.CloneLeads(root, 10));      // 12 + 10 = 22 aday
        await using var rig = await StartAsync(demo);

        var first = await rig.Client.GetDocumentAsync(Leads + "?sort=name_asc");
        Assert.Equal(20, first.QuerySelectorAll("tr[data-lead-id]").Length);
        var next = first.QuerySelector("nav.pager a[rel=next]")!.GetAttribute("href")!;
        Assert.Contains("sort=name_asc", next, StringComparison.Ordinal);
        Assert.Contains("page=2", next, StringComparison.Ordinal);
        Assert.Null(first.QuerySelector("nav.pager a[rel=prev]"));
        Assert.Contains("Sayfa 1 / 2", Flat(first.QuerySelector("nav.pager")!.TextContent), StringComparison.Ordinal);

        var second = await rig.Client.GetDocumentAsync(next);
        Assert.Equal(2, second.QuerySelectorAll("tr[data-lead-id]").Length);
        Assert.NotNull(second.QuerySelector("nav.pager a[rel=prev]"));
        Assert.Equal("21", second.QuerySelector("tr[data-lead-id] .col-rank")!.TextContent.Trim());

        var beyond = await rig.Client.GetDocumentAsync(Leads + "?page=99");
        Assert.Equal(2, beyond.QuerySelectorAll("tr[data-lead-id]").Length);
        Assert.Contains("Sayfa 2 / 2", Flat(beyond.QuerySelector("nav.pager")!.TextContent), StringComparison.Ordinal);
        Assert.Equal("22", Regex.Match(Flat(beyond.QuerySelector(".results-bar__count")!.TextContent), @"–(\d+)").Groups[1].Value);
    }

    // ---- Gerçek kaynak: DEMO işaretleri kaynağın kendi bayrağını izler ----

    [Fact]
    public async Task Demo_marks_follow_the_source_flag_and_are_not_invented_for_a_real_source()
    {
        await using var demo = await StartAsync();
        await using var real = await StartAsync();
        real.Source.IsDemoOverride = false;

        var demoDoc = await demo.Client.GetDocumentAsync(Leads);
        Assert.NotNull(demoDoc.QuerySelector("section.demo-banner"));
        Assert.NotNull(demoDoc.QuerySelector(".results-bar .badge-demo"));

        var realDoc = await real.Client.GetDocumentAsync(Leads);
        Assert.Null(realDoc.QuerySelector("section.demo-banner"));
        // Satır ve detay rozetleri verinin kendi isMock işaretinden gelir; fixture'daki adaylar hâlâ mock olduğundan görünür kalır.
        Assert.All(realDoc.QuerySelectorAll("tr[data-lead-id] .lead-sub"), sub => Assert.Contains("(örnek)", sub.TextContent, StringComparison.Ordinal));
    }

    private static string StripToken(string html) =>
        Regex.Replace(html, "(__RequestVerificationToken\" type=\"hidden\" value=\")[^\"]*", "$1", RegexOptions.None, TimeSpan.FromSeconds(5));
}
