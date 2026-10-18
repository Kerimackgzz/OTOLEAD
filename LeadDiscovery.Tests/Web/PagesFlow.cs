using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using LeadDiscovery.Web.Workers;

namespace LeadDiscovery.Tests.Web;

/// <summary>
/// INTEG-02 end to end through the real pipeline: Identity cookie, MVC pages, the in-process Application adapter,
/// the research worker and the lead pages. One flow, run on the in-memory store (always) and on PostgreSQL (CI).
/// Everything shown is mock/DEMO data; the test asserts that it is labelled as such.
/// </summary>
internal static partial class PagesFlow
{
    private const string Password = "Str0ng!Passw0rd";

    private static readonly string[] MockSource = ["Mock"];

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();

    [GeneratedRegex("/campaigns/([0-9a-f-]{36})/icp")]
    private static partial Regex CampaignPattern();

    [GeneratedRegex("name=\"ProposalId\" value=\"([^\"]+)\"")]
    private static partial Regex ProposalIdPattern();

    [GeneratedRegex("name=\"ProposalVersion\" value=\"([^\"]+)\"")]
    private static partial Regex ProposalVersionPattern();

    [GeneratedRegex("data-detail-url=\"([^\"]+)\"")]
    private static partial Regex DetailUrlPattern();

    public static async Task RunAsync(Func<HttpClient> newClient, ResearchJobWorker worker)
    {
        // Anonymous visitors are sent to sign in; the root of a signed-in user is the campaign list.
        using (var anonymous = newClient())
        {
            using var root = await anonymous.GetAsync("/");
            Assert.Equal(HttpStatusCode.Redirect, root.StatusCode);
            AssertLoginRedirect(root);
            using var list = await anonymous.GetAsync("/campaigns");
            Assert.Equal(HttpStatusCode.Redirect, list.StatusCode);
            AssertLoginRedirect(list);
        }

        using var alice = newClient();
        await RegisterAsync(alice);
        using (var root = await alice.GetAsync("/"))
        {
            Assert.Equal(HttpStatusCode.Redirect, root.StatusCode);
            Assert.Equal("/campaigns", root.Headers.Location?.OriginalString);
        }

        using (var empty = await alice.GetAsync("/campaigns"))
        {
            Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
            Assert.Contains("DEMO", await empty.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        // Create product + campaign + mock ICP proposal from the form.
        using var created = await PostAsync(alice, "/campaigns/new", new()
        {
            ["Name"] = "Virtual cards",
            ["Description"] = "Travel-friendly virtual cards without foreign fees",
            ["SalesModel"] = "B2C",
            ["Country"] = "GB",
            ["TargetIndustries"] = "Fintech",
            ["UseIcpProposal"] = "true"
        });
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var campaignId = CampaignPattern().Match(created.Headers.Location!.OriginalString).Groups[1].Value;
        Assert.NotEmpty(campaignId);

        // Review and approve the ICP (409/400 flows are covered by the Frontend tests).
        string proposalId;
        string proposalVersion;
        using (var review = await alice.GetAsync($"/campaigns/{campaignId}/icp"))
        {
            var html = await review.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, review.StatusCode);
            Assert.Contains("badge-demo", html, StringComparison.Ordinal);
            proposalId = WebUtility.HtmlDecode(ProposalIdPattern().Match(html).Groups[1].Value);
            proposalVersion = WebUtility.HtmlDecode(ProposalVersionPattern().Match(html).Groups[1].Value);
        }

        using (var approved = await PostAsync(alice, $"/campaigns/{campaignId}/icp", new()
        {
            ["ProposalId"] = proposalId,
            ["ProposalVersion"] = proposalVersion,
            ["Segments"] = "Everyday card users",
            ["Countries"] = "GB",
            ["Industries"] = "",
            ["SubIndustries"] = "",
            ["CompanySizes"] = "",
            ["JobTitles"] = "",
            ["Interests"] = "travel",
            ["PositiveKeywords"] = "virtual card",
            ["NegativeKeywords"] = "",
            ["NeedSignals"] = "foreign transaction fees",
            ["PlatformSuggestions"] = "Mock"
        }))
        {
            Assert.Equal(HttpStatusCode.Redirect, approved.StatusCode);
        }

        // Before the research has run the lead page is empty, not an error.
        using (var before = await alice.GetAsync($"/campaigns/{campaignId}/leads"))
        {
            Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        }

        // Start a research job with the same session (the API accepts the Identity cookie) and let the worker run it.
        using (var token = await alice.GetAsync("/api/v1/security/csrf-token"))
        {
            var csrf = (await token.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("requestToken").GetString()!;
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/campaigns/{campaignId}/research-jobs")
            {
                Content = JsonContent.Create(new { sources = MockSource })
            };
            request.Headers.Add("X-CSRF-TOKEN", csrf);
            using var started = await alice.SendAsync(request);
            Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        }

        Assert.True(await worker.RunOnceAsync(CancellationToken.None));

        // The lead page shows the mock candidates with their scores and DEMO/mock badges.
        string detailUrl;
        using (var leads = await alice.GetAsync($"/campaigns/{campaignId}/leads"))
        {
            var html = await leads.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, leads.StatusCode);
            Assert.Contains("demo_", html, StringComparison.Ordinal);
            Assert.Contains("badge-demo", html, StringComparison.Ordinal);
            Assert.Contains("DEMO VERİSİ", html, StringComparison.Ordinal);
            Assert.DoesNotContain("sourceKey", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Mock:demo-c-", html, StringComparison.Ordinal);
            detailUrl = WebUtility.HtmlDecode(DetailUrlPattern().Match(html).Groups[1].Value);
            Assert.NotEmpty(detailUrl);
        }

        using (var detail = await GetFetchAsync(alice, detailUrl))
        {
            Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
            Assert.NotEmpty(await detail.Content.ReadAsStringAsync());
        }

        // Another user: the same 404 as a missing record, never the owner's data.
        using var bob = newClient();
        await RegisterAsync(bob);
        foreach (var path in new[]
        {
            $"/campaigns/{campaignId}/icp",
            $"/campaigns/{campaignId}/leads",
            $"/campaigns/{campaignId}/edit",
            $"/campaigns/{Guid.NewGuid()}/icp",
            $"/campaigns/{Guid.NewGuid()}/leads"
        })
        {
            using var page = await bob.GetAsync(path);
            var body = await page.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
            Assert.DoesNotContain("Virtual cards", body, StringComparison.Ordinal);
            Assert.DoesNotContain("demo_", body, StringComparison.Ordinal);
        }

        using (var foreignDetail = await GetFetchAsync(bob, detailUrl))
        {
            Assert.Equal(HttpStatusCode.NotFound, foreignDetail.StatusCode);
            Assert.DoesNotContain("demo_", await foreignDetail.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        using (var bobList = await bob.GetAsync("/campaigns"))
        {
            Assert.DoesNotContain("Virtual cards", await bobList.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        // Sign out: pages redirect to sign-in, fetch and API calls get status codes, never a login page.
        var logoutToken = await ReadTokenAsync(alice, "/campaigns");
        using (var logout = await alice.PostAsync(
            "/account/logout",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = logoutToken })))
        {
            Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        }

        using (var page = await alice.GetAsync($"/campaigns/{campaignId}/leads"))
        {
            Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
            AssertLoginRedirect(page);
        }

        using (var fragment = await GetFetchAsync(alice, detailUrl))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, fragment.StatusCode);
            Assert.Null(fragment.Headers.Location);
        }

        using (var api = await alice.GetAsync("/api/v1/campaigns"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, api.StatusCode);
            Assert.Null(api.Headers.Location);
        }
    }

    // The authentication challenge redirects to an absolute sign-in URL that carries the return URL.
    private static void AssertLoginRedirect(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/login", response.Headers.Location?.AbsolutePath);
        Assert.Contains("ReturnUrl=", response.Headers.Location?.Query, StringComparison.Ordinal);
    }

    private static Task<HttpResponseMessage> GetFetchAsync(HttpClient client, string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("X-Requested-With", "fetch");
        return client.SendAsync(request);
    }

    internal static async Task RegisterAsync(HttpClient client)
    {
        using var response = await PostAsync(client, "/account/register", new()
        {
            ["Email"] = $"user-{Guid.NewGuid():N}@example.test",
            ["Password"] = Password,
            ["ConfirmPassword"] = Password
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task<string> ReadTokenAsync(HttpClient client, string path)
    {
        using var page = await client.GetAsync(path);
        var match = TokenPattern().Match(await page.Content.ReadAsStringAsync());
        Assert.True(match.Success, $"No antiforgery token found on {path}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string path,
        Dictionary<string, string> fields)
    {
        // Every form page carries its own antiforgery token.
        fields["__RequestVerificationToken"] = await ReadTokenAsync(client, path);
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }
}
