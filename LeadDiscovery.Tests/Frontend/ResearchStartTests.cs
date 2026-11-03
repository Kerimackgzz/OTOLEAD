using System.Net;
using System.Text.RegularExpressions;
using LeadDiscovery.Tests.Frontend.Hosting;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Adapters.Demo;
using LeadDiscovery.Web.ViewModels.Leads;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Tests.Frontend;

/// <summary>
/// "Araştırmayı başlat" dilimi (v1 §7, INTEG-02): DEMO kaynağı, sunum mantığı ve sayfalar. Kullanıcıya yalnızca sabit Türkçe metin
/// gösterilir; sunucunun metni, hata iletisi ve iz bilgisi sızmaz.
/// </summary>
public sealed class ResearchStartTests
{
    private const string Secret = "GIZLI-SAGLAYICI-AYRINTISI";

    private static readonly string FintechLeads = $"/campaigns/{DemoIds.FintechCampaign}/leads";
    private static readonly string FintechIcp = $"/campaigns/{DemoIds.FintechCampaign}/icp";

    // ---- DEMO kaynağı ----

    [Fact]
    public async Task Demo_job_starts_queued_and_advances_one_step_per_read_without_adding_candidates()
    {
        var source = TestSupport.NewDemoSource();

        var started = await source.StartResearchAsync(DemoIds.B2BCampaign, new ResearchStartRequestDto(["LinkedIn", "LinkedIn"]));
        var running = await source.GetResearchJobAsync(DemoIds.B2BCampaign, started.Id);
        var done = await source.GetResearchJobAsync(DemoIds.B2BCampaign, started.Id);

        Assert.Equal(("Queued", 0, true), (started.Status, started.Progress, started.IsMock));
        Assert.Equal(new[] { "LinkedIn" }, started.Sources);
        Assert.Equal(("Running", 50), (running.Status, running.Progress));
        Assert.Equal(("Completed", 100), (done.Status, done.Progress));
        Assert.NotNull(done.FinishedAt);
        Assert.Equal(0, (await source.GetLeadsAsync(DemoIds.B2BCampaign, new LeadQuery())).TotalCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Nope")]
    public async Task Demo_job_rejects_empty_or_unknown_sources_with_a_validation_problem(string source)
    {
        var problem = await Assert.ThrowsAsync<ContractProblemException>(() =>
            TestSupport.NewDemoSource().StartResearchAsync(DemoIds.FintechCampaign, new ResearchStartRequestDto(source.Length == 0 ? [] : [source])));

        Assert.Equal(ProblemKind.Validation, problem.Kind);
        Assert.Contains("sources", problem.Errors.Keys);
    }

    [Fact]
    public async Task Demo_jobs_are_scoped_to_their_campaign_and_unknown_ids_are_404()
    {
        var source = TestSupport.NewDemoSource();
        var job = await source.StartResearchAsync(DemoIds.FintechCampaign, new ResearchStartRequestDto(["Mock"]));

        foreach (var call in new Func<Task>[]
                 {
                     () => source.GetResearchJobAsync(DemoIds.B2BCampaign, job.Id),
                     () => source.GetResearchJobAsync(DemoIds.FintechCampaign, DemoIds.Unknown),
                     () => source.StartResearchAsync(DemoIds.Unknown, new ResearchStartRequestDto(["Mock"]))
                 })
            Assert.Equal(ProblemKind.NotFound, (await Assert.ThrowsAsync<ContractProblemException>(call)).Kind);
    }

    // ---- Presenter ----

    [Fact]
    public async Task Presenter_sends_the_sources_suggested_by_the_approved_icp()
    {
        var source = new TestWorkspaceSource(TestSupport.NewDemoSource());

        var result = await new WorkspacePresenter(source).StartResearchAsync(DemoIds.FintechCampaign);

        Assert.True(result!.Succeeded);
        Assert.False(string.IsNullOrEmpty(result.JobId));
        Assert.Equal(new[] { "Reddit", "IndustryForum" }, source.LastResearchStart!.Sources);
    }

    [Fact]
    public async Task Presenter_falls_back_to_the_mock_source_when_the_approved_icp_suggests_none()
    {
        var demo = TestSupport.NewDemoSourceWith(root => root["approvedIcps"]![0]!["profile"]!["platformSuggestions"] = new System.Text.Json.Nodes.JsonArray());
        var source = new TestWorkspaceSource(demo);

        var result = await new WorkspacePresenter(source).StartResearchAsync(DemoIds.FintechCampaign);

        Assert.True(result!.Succeeded);
        Assert.Equal(new[] { "Mock" }, source.LastResearchStart!.Sources);
    }

    [Fact]
    public async Task Presenter_does_not_call_the_backend_while_the_icp_is_not_approved()
    {
        var source = new TestWorkspaceSource(TestSupport.NewDemoSource());

        var result = await new WorkspacePresenter(source).StartResearchAsync(DemoIds.B2BCampaign);

        Assert.Equal((ResearchStartOutcome.Invalid, ResearchMessages.IcpNotApproved), (result!.Outcome, result.Message));
        Assert.Equal(0, source.StartResearchCalls);
    }

    [Fact]
    public async Task Presenter_maps_unknown_campaigns_to_null_and_lets_401_and_403_propagate()
    {
        var presenter = new WorkspacePresenter(new TestWorkspaceSource(TestSupport.NewDemoSource()));
        Assert.Null(await presenter.StartResearchAsync(DemoIds.Unknown));

        foreach (var kind in new[] { ProblemKind.Unauthorized, ProblemKind.Forbidden })
        {
            var source = new TestWorkspaceSource(TestSupport.NewDemoSource());
            source.Faults[nameof(IWorkspaceDataSource.StartResearchAsync)] = new ContractProblemException(kind);
            var problem = await Assert.ThrowsAsync<ContractProblemException>(() => new WorkspacePresenter(source).StartResearchAsync(DemoIds.FintechCampaign));
            Assert.Equal(kind, problem.Kind);
        }
    }

    public static TheoryData<Exception, ResearchStartOutcome, string> Faults() => new()
    {
        { new ContractProblemException(ProblemKind.Validation, new Dictionary<string, string[]> { ["sources"] = [Secret] }, "00-iz"), ResearchStartOutcome.Invalid, ResearchMessages.Invalid },
        { new ContractProblemException(ProblemKind.IcpVersionConflict, traceId: "00-iz"), ResearchStartOutcome.Conflict, ResearchMessages.Conflict },
        { new DataSourceUnavailableException(Secret), ResearchStartOutcome.Unavailable, ResearchMessages.Unavailable }
    };

    [Theory]
    [MemberData(nameof(Faults))]
    public async Task Presenter_turns_failures_into_fixed_turkish_messages_without_the_server_text(Exception fault, ResearchStartOutcome outcome, string message)
    {
        var source = new TestWorkspaceSource(TestSupport.NewDemoSource());
        source.Faults[nameof(IWorkspaceDataSource.StartResearchAsync)] = fault;

        var result = await new WorkspacePresenter(source).StartResearchAsync(DemoIds.FintechCampaign);

        Assert.Equal((outcome, message), (result!.Outcome, result.Message));
        Assert.DoesNotContain(Secret, result.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, result.Reference ?? string.Empty, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SourceUnavailable")]
    [InlineData("PermissionDenied")]
    [InlineData("RateLimited")]
    [InlineData("Timeout")]
    [InlineData("TransientProviderFailure")]
    [InlineData("InvalidProviderResponse")]
    [InlineData("Cancelled")]
    [InlineData("SomethingNew")]
    public void Every_error_code_has_a_fixed_turkish_text_and_unknown_codes_fall_back(string code)
    {
        var text = ResearchMessages.Error(code);

        Assert.False(string.IsNullOrWhiteSpace(text));
        Assert.DoesNotContain(code, text, StringComparison.Ordinal);
    }

    // ---- Sayfalar ----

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
                services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
                services.AddWorkspaceDataSource(_ => source);
                services.AddLeadWorkspace();
            },
            app => app.UseAuthentication());
        return new Rig(host, host.CreateClient(), source);
    }

    private static string Flat(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    [Fact]
    public async Task The_start_button_appears_only_for_campaigns_with_an_approved_icp()
    {
        await using var rig = await StartAsync();

        var approvedLeads = await rig.Client.GetDocumentAsync(FintechLeads);
        var approvedIcp = await rig.Client.GetDocumentAsync(FintechIcp);
        var proposedLeads = await rig.Client.GetDocumentAsync($"/campaigns/{DemoIds.B2BCampaign}/leads");
        var proposedIcp = await rig.Client.GetDocumentAsync($"/campaigns/{DemoIds.B2BCampaign}/icp");

        foreach (var (name, doc) in new[] { ("leads", approvedLeads), ("icp", approvedIcp) })
        {
            var form = doc.QuerySelector("form.research-start");
            Assert.True(form is not null, $"{name} sayfasında araştırma formu yok");
            Assert.Equal("post", form.GetAttribute("method"));
            Assert.Equal($"/campaigns/{DemoIds.FintechCampaign}/research", form.GetAttribute("action"));
            Assert.NotNull(form.QuerySelector("input[name=__RequestVerificationToken]"));
            Assert.Equal("Araştırmayı başlat", form.QuerySelector("button")!.TextContent.Trim());
            PageAudit.AssertAll(doc, "research-start");
        }

        Assert.Null(proposedLeads.QuerySelector("form.research-start"));
        Assert.Null(proposedIcp.QuerySelector("form.research-start"));
    }

    [Fact]
    public async Task Starting_research_redirects_to_the_lead_page_and_shows_the_job_status_until_it_completes()
    {
        await using var rig = await StartAsync();

        var response = await rig.Client.PostFormAsync(FintechLeads, $"/campaigns/{DemoIds.FintechCampaign}/research", new());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.OriginalString;
        Assert.StartsWith(FintechLeads + "?job=", location, StringComparison.Ordinal);
        Assert.Equal(1, rig.Source.StartResearchCalls);

        var running = await rig.Client.GetDocumentAsync(location);
        var status = running.QuerySelector("[data-research-status]")!;
        Assert.Contains("Araştırma: Çalışıyor", Flat(status.TextContent), StringComparison.Ordinal);
        Assert.Equal("true", status.GetAttribute("data-research-active"));
        Assert.Equal("status", status.GetAttribute("role"));
        Assert.Contains("Araştırma başlatıldı.", Flat(running.QuerySelector("main")!.TextContent), StringComparison.Ordinal);
        Assert.NotNull(status.QuerySelector(".badge-demo"));                                   // mock iş DEMO rozetiyle
        Assert.Null(running.QuerySelector("form.research-start"));                              // etkin iş varken yeniden başlatılmaz

        // Yükleme ekranı: başlık, sırayla gösterilen adımlar, akan çubuk; sahte yüzde yok. Durum v1 ucundan sorgulanır.
        Assert.Contains("research-loader", status.ClassName, StringComparison.Ordinal);
        Assert.Contains("Müşteriler aranıyor", Flat(status.TextContent), StringComparison.Ordinal);
        Assert.Equal(4, status.QuerySelectorAll("[data-research-steps] li").Length);
        Assert.NotNull(status.QuerySelector(".research-loader__bar"));
        Assert.DoesNotContain("%", Flat(status.TextContent), StringComparison.Ordinal);
        var jobId = location[(location.IndexOf("?job=", StringComparison.Ordinal) + 5)..];
        Assert.Equal(
            $"/api/v1/campaigns/{DemoIds.FintechCampaign}/research-jobs/{jobId}",
            status.Closest("[data-research-poll]")!.GetAttribute("data-research-poll"));
        PageAudit.AssertAll(running, location);

        var done = await rig.Client.GetDocumentAsync(location);
        var finished = done.QuerySelector("[data-research-status]")!;
        Assert.Contains("Araştırma: Tamamlandı", Flat(finished.TextContent), StringComparison.Ordinal);
        Assert.Equal("false", finished.GetAttribute("data-research-active"));
        Assert.Null(done.QuerySelector(".research-loader"));
        Assert.NotNull(done.QuerySelector("form.research-start"));
    }

    [Fact]
    public async Task Starting_research_without_an_approved_icp_shows_a_fixed_message_and_never_calls_the_backend()
    {
        await using var rig = await StartAsync();

        var response = await rig.Client.PostFormAsync(FintechLeads, $"/campaigns/{DemoIds.B2BCampaign}/research", new());
        var page = await rig.Client.GetDocumentAsync(response.Headers.Location!.OriginalString);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(0, rig.Source.StartResearchCalls);
        Assert.Contains(ResearchMessages.IcpNotApproved, Flat(page.QuerySelector("main [role=alert]")!.TextContent), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Faults))]
    public async Task Failed_starts_are_shown_as_a_fixed_alert_and_leak_nothing(Exception fault, ResearchStartOutcome outcome, string message)
    {
        _ = outcome;
        await using var rig = await StartAsync();
        rig.Source.Faults[nameof(IWorkspaceDataSource.StartResearchAsync)] = fault;

        var response = await rig.Client.PostFormAsync(FintechLeads, $"/campaigns/{DemoIds.FintechCampaign}/research", new());
        var html = await (await rig.Client.GetAsync(response.Headers.Location!.OriginalString)).Content.ReadAsStringAsync();
        var doc = await HtmlClient.ParseHtmlAsync(html);

        Assert.DoesNotContain(Secret, html, StringComparison.Ordinal);
        Assert.Contains(message, Flat(doc.QuerySelector("main [role=alert]")!.TextContent), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Starting_research_for_an_unknown_campaign_is_the_shared_404()
    {
        await using var rig = await StartAsync();

        var response = await rig.Client.PostFormAsync(FintechLeads, $"/campaigns/{DemoIds.Unknown}/research", new());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_job_parameter_that_is_not_a_guid_or_not_this_campaigns_job_is_ignored_without_an_error_page()
    {
        await using var rig = await StartAsync();
        var foreign = await rig.Source.StartResearchAsync(DemoIds.B2BCampaign, new ResearchStartRequestDto(["LinkedIn"]));

        foreach (var job in new[] { "../etc/passwd", "<script>", DemoIds.Unknown, foreign.Id })
        {
            var response = await rig.Client.GetAsync($"{FintechLeads}?job={Uri.EscapeDataString(job)}");
            var doc = await HtmlClient.ParseAsync(response);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Null(doc.QuerySelector("[data-research-status]"));
        }
    }

    [Fact]
    public async Task A_blocked_job_shows_text_from_the_error_code_not_the_server_message()
    {
        await using var rig = await StartAsync();
        rig.Source.JobTransform = job => job with
        {
            Status = "Blocked",
            Progress = null,
            Error = new ResearchJobErrorDto("SourceUnavailable", false, null, Secret)
        };
        var job = await rig.Source.StartResearchAsync(DemoIds.FintechCampaign, new ResearchStartRequestDto(["Reddit"]));

        var html = await (await rig.Client.GetAsync($"{FintechLeads}?job={job.Id}")).Content.ReadAsStringAsync();
        var doc = await HtmlClient.ParseHtmlAsync(html);
        var status = doc.QuerySelector("[data-research-status]")!;

        Assert.DoesNotContain(Secret, html, StringComparison.Ordinal);
        Assert.Equal("alert", status.GetAttribute("role"));
        Assert.Contains("Araştırma: Engellendi", Flat(status.TextContent), StringComparison.Ordinal);
        Assert.Contains(ResearchMessages.Error("SourceUnavailable"), Flat(status.TextContent), StringComparison.Ordinal);
        Assert.Equal("false", status.GetAttribute("data-research-active"));
    }

    [Fact]
    public async Task A_job_status_that_cannot_be_read_does_not_break_the_lead_page()
    {
        await using var rig = await StartAsync();
        var job = await rig.Source.StartResearchAsync(DemoIds.FintechCampaign, new ResearchStartRequestDto(["Reddit"]));
        rig.Source.Faults[nameof(IWorkspaceDataSource.GetResearchJobAsync)] = new DataSourceUnavailableException(Secret);

        var response = await rig.Client.GetAsync($"{FintechLeads}?job={job.Id}");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(Secret, html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-research-status", html, StringComparison.Ordinal);
    }

    [Fact]
    public void The_loader_polls_the_job_and_falls_back_to_a_bounded_number_of_refreshes()
    {
        var script = File.ReadAllText(TestSupport.WebFile("wwwroot/js/research-loader.js"));

        Assert.Contains("data-research-active=true", script, StringComparison.Ordinal);
        Assert.Contains("data-research-poll", script, StringComparison.Ordinal);
        Assert.Contains("count >= 30", script, StringComparison.Ordinal);       // yedek yenileme sınırlı
        Assert.Contains("maxPollMs", script, StringComparison.Ordinal);          // sorgu süresi sınırlı
        Assert.Contains("sessionStorage", script, StringComparison.Ordinal);
        // Yanıt metni sayfaya yazılmaz: yalnızca durum ve zaman alanları okunur.
        Assert.DoesNotContain("innerHTML", script, StringComparison.Ordinal);
        Assert.DoesNotContain("job.error", script, StringComparison.Ordinal);
        Assert.DoesNotContain("detail", script, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Job_ids_in_queries_are_normalized_to_guids_or_dropped()
    {
        Assert.Null(new LeadQueryViewModel { Job = "x" }.Normalize().Job);
        Assert.Equal(DemoIds.Unknown, new LeadQueryViewModel { Job = DemoIds.Unknown.ToUpperInvariant() }.Normalize().Job);
        Assert.DoesNotContain("job=", new LeadQueryViewModel { Job = DemoIds.Unknown }.Normalize().ToUrl("/p", selected: "a"), StringComparison.Ordinal);
    }
}
