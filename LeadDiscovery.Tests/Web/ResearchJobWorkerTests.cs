using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LeadDiscovery.Application.Research;
using LeadDiscovery.Infrastructure.Persistence;
using LeadDiscovery.Web.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LeadDiscovery.Tests.Web;

/// <summary>
/// INTEG-01 Backend, end to end over HTTP with the real worker: mock AI proposal, ICP approval, a research job that
/// the hosted worker runs, and the resulting campaign-context leads. Everything is DEMO/mock data.
/// </summary>
public sealed class ResearchJobWorkerTests
{
    private static readonly string[] MockSource = ["Mock"];
    private static readonly string[] LinkedInSource = ["LinkedIn"];

    [Fact]
    public async Task TheWorkerRunsAQueuedMockJobAndTheLeadsAppearInTheCampaign()
    {
        await using var factory = new ApiWebApplicationFactory(workerEnabled: true);
        var user = Guid.NewGuid();
        using var client = factory.CreateApiClient(user);
        var csrf = await GetCsrfTokenAsync(client);
        var campaignId = await CreateCampaignAsync(client, csrf);
        await ProposeAndApproveAsync(client, csrf, campaignId);

        var job = await StartJobAsync(client, csrf, campaignId, MockSource);
        Assert.Equal("Queued", job.GetProperty("status").GetString());
        var finished = await WaitForTerminalAsync(client, campaignId, job.GetProperty("id").GetGuid());

        Assert.Equal("Completed", finished.GetProperty("status").GetString());
        Assert.Equal(100, finished.GetProperty("progress").GetInt32());
        Assert.Equal(JsonValueKind.Null, finished.GetProperty("error").ValueKind);
        Assert.True(finished.GetProperty("isMock").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, finished.GetProperty("startedAt").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, finished.GetProperty("finishedAt").ValueKind);

        using var list = await client.GetAsync($"/api/v1/campaigns/{campaignId}/leads?pageSize=100");
        var page = await list.Content.ReadFromJsonAsync<JsonElement>();
        var total = page.GetProperty("totalCount").GetInt64();
        Assert.True(total > 0);
        Assert.All(page.GetProperty("items").EnumerateArray(), item =>
        {
            Assert.True(item.GetProperty("candidate").GetProperty("isMock").GetBoolean());
            Assert.Equal("Mock", item.GetProperty("candidate").GetProperty("sourceType").GetString());
            // Analysis ran through the mock AI port; the score object always comes from the backend.
            Assert.Equal(JsonValueKind.Object, item.GetProperty("score").ValueKind);
        });
        var raw = page.GetRawText();
        Assert.DoesNotContain("sourceKey", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sourceExternalId", raw, StringComparison.OrdinalIgnoreCase);
        // The fictional demo.invalid URL embeds the fixture id by design; the persisted SourceKey form must never appear.
        Assert.DoesNotContain("Mock:demo-c-", raw, StringComparison.Ordinal);

        var leadId = page.GetProperty("items")[0].GetProperty("leadId").GetGuid();
        using var detail = await client.GetAsync($"/api/v1/campaigns/{campaignId}/leads/{leadId}");
        var detailBody = await detail.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var analysis = detailBody.GetProperty("analysis");
        Assert.True(analysis.GetProperty("isMock").GetBoolean());
        Assert.Equal("mock", analysis.GetProperty("provider").GetString());
        Assert.StartsWith("lead.analyze", analysis.GetProperty("promptVersion").GetString(), StringComparison.Ordinal);
        var metrics = analysis.GetProperty("metrics").EnumerateArray().ToArray();
        Assert.Equal(9, metrics.Length);
        // The mock never invents price or timing evidence: null means "no evidence", never zero.
        Assert.All(
            metrics.Where(metric => metric.GetProperty("criterion").GetString() is "price_fit" or "purchase_timing"),
            metric => Assert.Equal(JsonValueKind.Null, metric.GetProperty("value").ValueKind));
        var score = detailBody.GetProperty("score");
        Assert.Equal("b2c-v1", score.GetProperty("weightVersion").GetString());
        Assert.Equal(5, score.GetProperty("breakdown").GetArrayLength());
        Assert.InRange(score.GetProperty("confidence").GetInt32(), 0, 100);
        Assert.Contains(
            page.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("score").GetProperty("totalScore").ValueKind == JsonValueKind.Number);

        using var summary = await client.GetAsync($"/api/v1/campaigns/{campaignId}");
        var campaign = await summary.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(total, campaign.GetProperty("leadCount").GetInt64());
        Assert.True(campaign.GetProperty("containsMockData").GetBoolean());
        Assert.Equal("Approved", campaign.GetProperty("icpStatus").GetString());
    }

    [Fact]
    public async Task AnUnavailablePlatformEndsBlockedWithATypedSafeError()
    {
        await using var factory = new ApiWebApplicationFactory(workerEnabled: true);
        using var client = factory.CreateApiClient(Guid.NewGuid());
        var csrf = await GetCsrfTokenAsync(client);
        var campaignId = await CreateCampaignAsync(client, csrf);

        var job = await StartJobAsync(client, csrf, campaignId, LinkedInSource);
        var finished = await WaitForTerminalAsync(client, campaignId, job.GetProperty("id").GetGuid());

        Assert.Equal("Blocked", finished.GetProperty("status").GetString());
        var error = finished.GetProperty("error");
        Assert.Equal("PermissionDenied", error.GetProperty("code").GetString());
        Assert.False(error.GetProperty("retryable").GetBoolean());
        Assert.Equal(JsonValueKind.Null, error.GetProperty("retryAfter").ValueKind);
        Assert.Equal(
            ResearchJobErrors.Message(ResearchJobErrorCode.PermissionDenied),
            error.GetProperty("message").GetString());
        var raw = finished.GetRawText();
        Assert.DoesNotContain("source_", raw, StringComparison.OrdinalIgnoreCase);

        using var list = await client.GetAsync($"/api/v1/campaigns/{campaignId}/leads");
        var page = await list.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, page.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task EachJobRunsAsItsOwnerSoTwoUsersNeverShareLeads()
    {
        await using var factory = new ApiWebApplicationFactory(workerEnabled: true);
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();
        using var aliceClient = factory.CreateApiClient(alice);
        using var bobClient = factory.CreateApiClient(bob);
        var aliceCsrf = await GetCsrfTokenAsync(aliceClient);
        var bobCsrf = await GetCsrfTokenAsync(bobClient);
        var aliceCampaign = await CreateCampaignAsync(aliceClient, aliceCsrf);
        var bobCampaign = await CreateCampaignAsync(bobClient, bobCsrf);

        var aliceJob = await StartJobAsync(aliceClient, aliceCsrf, aliceCampaign, MockSource);
        var bobJob = await StartJobAsync(bobClient, bobCsrf, bobCampaign, MockSource);
        await WaitForTerminalAsync(aliceClient, aliceCampaign, aliceJob.GetProperty("id").GetGuid());
        await WaitForTerminalAsync(bobClient, bobCampaign, bobJob.GetProperty("id").GetGuid());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var links = await db.CampaignLeads.AsNoTracking().ToListAsync();
        var campaignOwners = await db.Campaigns.AsNoTracking().ToDictionaryAsync(campaign => campaign.Id, campaign => campaign.OwnerUserId);
        var leadOwners = await db.Leads.AsNoTracking().ToDictionaryAsync(lead => lead.Id, lead => lead.OwnerUserId);
        Assert.NotEmpty(links);
        Assert.All(links, link =>
        {
            Assert.Equal(campaignOwners[link.CampaignId], link.OwnerUserId);
            Assert.Equal(leadOwners[link.LeadId], link.OwnerUserId);
        });
        Assert.Equal(2, links.Select(link => link.OwnerUserId).Distinct().Count());
        Assert.Equal(links.Count, await db.Leads.CountAsync());

        using var foreign = await aliceClient.GetAsync($"/api/v1/campaigns/{bobCampaign}/leads");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Fact]
    public async Task AnUnexpectedRunnerCrashEndsTheJobFailedWithAGenericRetryableError()
    {
        await using var factory = new ApiWebApplicationFactory(services =>
        {
            services.RemoveAll<IResearchJobRunner>();
            services.AddScoped<IResearchJobRunner, CrashingRunner>();
        });
        using var client = factory.CreateApiClient(Guid.NewGuid());
        var csrf = await GetCsrfTokenAsync(client);
        var campaignId = await CreateCampaignAsync(client, csrf);
        var job = await StartJobAsync(client, csrf, campaignId, MockSource);
        var jobId = job.GetProperty("id").GetGuid();

        var worked = await factory.Services.GetRequiredService<ResearchJobWorker>().RunOnceAsync(CancellationToken.None);

        Assert.True(worked);
        using var response = await client.GetAsync($"/api/v1/campaigns/{campaignId}/research-jobs/{jobId}");
        var state = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Failed", state.GetProperty("status").GetString());
        Assert.Equal("TransientProviderFailure", state.GetProperty("error").GetProperty("code").GetString());
        Assert.True(state.GetProperty("error").GetProperty("retryable").GetBoolean());
        Assert.DoesNotContain("runner-secret-detail", state.GetRawText(), StringComparison.Ordinal);

        Assert.False(await factory.Services.GetRequiredService<ResearchJobWorker>().RunOnceAsync(CancellationToken.None));
    }

    private sealed class CrashingRunner : IResearchJobRunner
    {
        public Task<ResearchJobResult> RunAsync(ResearchJobExecution execution, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("runner-secret-detail");
    }

    private static async Task<JsonElement> WaitForTerminalAsync(HttpClient client, Guid campaignId, Guid jobId)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromSeconds(20))
        {
            using var response = await client.GetAsync($"/api/v1/campaigns/{campaignId}/research-jobs/{jobId}");
            var job = await response.Content.ReadFromJsonAsync<JsonElement>();
            if (job.GetProperty("status").GetString() is "Completed" or "Failed" or "Blocked" or "Cancelled")
                return job;

            await Task.Delay(50);
        }

        throw new TimeoutException("The research job did not finish in time.");
    }

    private static async Task<JsonElement> StartJobAsync(HttpClient client, string csrf, Guid campaignId, string[] sources)
    {
        using var response = await SendAsync(
            client, HttpMethod.Post, $"/api/v1/campaigns/{campaignId}/research-jobs", new { sources }, csrf);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task ProposeAndApproveAsync(HttpClient client, string csrf, Guid campaignId)
    {
        var root = $"/api/v1/campaigns/{campaignId}/icp";
        using var propose = await SendAsync(client, HttpMethod.Post, $"{root}/propose", new { mode = "Ai" }, csrf);
        Assert.Equal(HttpStatusCode.Accepted, propose.StatusCode);
        var proposal = await propose.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(proposal.GetProperty("isMock").GetBoolean());

        var profile = new Dictionary<string, object>
        {
            ["segments"] = Array.Empty<string>(),
            ["countries"] = Array.Empty<string>(),
            ["industries"] = Array.Empty<string>(),
            ["subIndustries"] = Array.Empty<string>(),
            ["companySizes"] = Array.Empty<string>(),
            ["jobTitles"] = Array.Empty<string>(),
            ["interests"] = Array.Empty<string>(),
            ["positiveKeywords"] = new[] { "virtual card" },
            ["negativeKeywords"] = Array.Empty<string>(),
            ["platformSuggestions"] = MockSource,
            ["needSignals"] = Array.Empty<string>()
        };
        using var approve = await SendAsync(
            client,
            HttpMethod.Put,
            $"{root}/approve",
            new
            {
                proposalId = proposal.GetProperty("proposalId").GetGuid(),
                proposalVersion = proposal.GetProperty("proposalVersion").GetString(),
                profile
            },
            csrf);
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
    }

    private static async Task<Guid> CreateCampaignAsync(HttpClient client, string csrf)
    {
        using var product = await SendAsync(client, HttpMethod.Post, "/api/v1/products", new
        {
            name = "Treasury Flow",
            description = "Cash visibility",
            solvedProblem = (string?)null,
            country = "GB",
            region = (string?)null,
            minPrice = (decimal?)null,
            maxPrice = (decimal?)null,
            currency = (string?)null,
            salesModel = "B2C",
            targetIndustries = Array.Empty<string>(),
            notes = (string?)null
        }, csrf);
        product.EnsureSuccessStatusCode();
        var productId = (await product.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var campaign = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/campaigns",
            new { productId, name = "UK card users", description = (string?)null },
            csrf);
        campaign.EnsureSuccessStatusCode();
        return (await campaign.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<string> GetCsrfTokenAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/security/csrf-token");
        response.EnsureSuccessStatusCode();
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();
        return document.GetProperty("requestToken").GetString()!;
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string uri,
        object? body,
        string csrfToken)
    {
        var request = new HttpRequestMessage(method, uri);
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return client.SendAsync(request);
    }
}
