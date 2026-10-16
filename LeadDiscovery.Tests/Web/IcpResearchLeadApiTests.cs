using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static LeadDiscovery.Tests.Backend.BackendTestSupport;

namespace LeadDiscovery.Tests.Web;

public sealed class IcpResearchLeadApiTests
{
    private static readonly string[] TwoSources = ["LinkedIn", "CompanyWebsite"];
    private static readonly string[] UnknownSource = ["Telepathy"];
    private static readonly string[] MockSource = ["Mock"];

    private static readonly string[] ProfileKeys =
    [
        "segments", "countries", "industries", "subIndustries", "companySizes", "jobTitles",
        "interests", "positiveKeywords", "negativeKeywords", "platformSuggestions", "needSignals"
    ];

    [Fact]
    public async Task EveryBack03RouteRequiresAuthenticationWithoutRedirect()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateApiClient();
        var campaign = Guid.NewGuid();

        foreach (var (method, uri) in new[]
        {
            (HttpMethod.Post, $"/api/v1/campaigns/{campaign}/icp/propose"),
            (HttpMethod.Get, $"/api/v1/campaigns/{campaign}/icp"),
            (HttpMethod.Get, $"/api/v1/campaigns/{campaign}/icp/proposals/{Guid.NewGuid()}"),
            (HttpMethod.Put, $"/api/v1/campaigns/{campaign}/icp/approve"),
            (HttpMethod.Post, $"/api/v1/campaigns/{campaign}/research-jobs"),
            (HttpMethod.Get, $"/api/v1/campaigns/{campaign}/research-jobs/{Guid.NewGuid()}"),
            (HttpMethod.Get, $"/api/v1/campaigns/{campaign}/leads"),
            (HttpMethod.Get, $"/api/v1/campaigns/{campaign}/leads/{Guid.NewGuid()}")
        })
        {
            using var response = await client.SendAsync(new HttpRequestMessage(method, uri));
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Null(response.Headers.Location);
            AssertProblemJson(response);
        }
    }

    [Fact]
    public async Task MutatingBack03RoutesRejectMissingAntiforgeryTokenWith400()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateApiClient(Guid.NewGuid());
        var campaign = Guid.NewGuid();

        foreach (var (method, uri) in new[]
        {
            (HttpMethod.Post, $"/api/v1/campaigns/{campaign}/icp/propose"),
            (HttpMethod.Put, $"/api/v1/campaigns/{campaign}/icp/approve"),
            (HttpMethod.Post, $"/api/v1/campaigns/{campaign}/research-jobs")
        })
        {
            using var response = await client.SendAsync(new HttpRequestMessage(method, uri)
            {
                Content = JsonContent.Create(new { mode = "Manual" })
            });
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            AssertProblemJson(response);
            Assert.Equal(
                "urn:leaddiscovery:problem:csrf-validation-failed",
                problem.GetProperty("type").GetString());
        }
    }

    [Fact]
    public async Task IcpProposeApproveFlowUsesContractShapesAndVersionConflict()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateApiClient(Guid.NewGuid());
        var csrf = await GetCsrfTokenAsync(client);
        var campaignId = await CreateCampaignAsync(client, csrf);
        var icpRoot = $"/api/v1/campaigns/{campaignId}/icp";

        using var noIcp = await client.GetAsync(icpRoot);
        await AssertHiddenNotFoundAsync(noIcp);

        using var propose = await SendAsync(
            client, HttpMethod.Post, $"{icpRoot}/propose", new { mode = "Manual", additionalContext = (string?)null }, csrf);
        var proposal = await propose.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Accepted, propose.StatusCode);
        var proposalId = proposal.GetProperty("proposalId").GetGuid();
        var proposalVersion = proposal.GetProperty("proposalVersion").GetString()!;
        Assert.EndsWith($"{icpRoot}/proposals/{proposalId}", propose.Headers.Location?.OriginalString);
        Assert.Equal("Proposed", proposal.GetProperty("status").GetString());
        Assert.Equal("Manual", proposal.GetProperty("mode").GetString());
        Assert.Equal(1, proposal.GetProperty("revision").GetInt32());
        Assert.False(proposal.GetProperty("isMock").GetBoolean());
        AssertHasAllProfileArrays(proposal.GetProperty("profile"));

        using var current = await client.GetAsync(icpRoot);
        var currentBody = await current.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        Assert.Equal("Proposed", currentBody.GetProperty("status").GetString());
        Assert.Equal(proposalVersion, currentBody.GetProperty("proposalVersion").GetString());

        using var campaignBefore = await client.GetAsync($"/api/v1/campaigns/{campaignId}");
        var summaryBefore = await campaignBefore.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Proposed", summaryBefore.GetProperty("icpStatus").GetString());

        var edited = ProfileBody(countries: ["gb"]);
        using var stale = await SendAsync(
            client, HttpMethod.Put, $"{icpRoot}/approve",
            new { proposalId, proposalVersion = "pv_stale", profile = edited }, csrf);
        var staleProblem = await stale.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        AssertProblemJson(stale);
        Assert.Equal("urn:leaddiscovery:problem:icp-version-conflict", staleProblem.GetProperty("type").GetString());
        Assert.DoesNotContain(proposalVersion, staleProblem.GetRawText(), StringComparison.Ordinal);

        using var approve = await SendAsync(
            client, HttpMethod.Put, $"{icpRoot}/approve",
            new { proposalId, proposalVersion, profile = edited }, csrf);
        var approved = await approve.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
        Assert.Equal("Approved", approved.GetProperty("status").GetString());
        Assert.Equal(2, approved.GetProperty("revision").GetInt32());
        Assert.StartsWith("iv_", approved.GetProperty("profileVersion").GetString());
        Assert.Equal("GB", approved.GetProperty("profile").GetProperty("countries")[0].GetString());
        Assert.True(approved.TryGetProperty("approvedAt", out _));

        using var original = await client.GetAsync($"{icpRoot}/proposals/{proposalId}");
        var originalBody = await original.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(originalBody.GetProperty("profile").GetProperty("countries").EnumerateArray());

        using var campaignAfter = await client.GetAsync($"/api/v1/campaigns/{campaignId}");
        var summaryAfter = await campaignAfter.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Approved", summaryAfter.GetProperty("icpStatus").GetString());
    }

    [Fact]
    public async Task IcpApproveRejectsMissingArraysUserEditsAndUnknownCountryWith400()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateApiClient(Guid.NewGuid());
        var csrf = await GetCsrfTokenAsync(client);
        var campaignId = await CreateCampaignAsync(client, csrf);
        var icpRoot = $"/api/v1/campaigns/{campaignId}/icp";
        using var propose = await SendAsync(client, HttpMethod.Post, $"{icpRoot}/propose", new { mode = "Manual" }, csrf);
        var proposal = await propose.Content.ReadFromJsonAsync<JsonElement>();
        var proposalId = proposal.GetProperty("proposalId").GetGuid();
        var version = proposal.GetProperty("proposalVersion").GetString();

        var withoutTwo = ProfileBody();
        withoutTwo.Remove("negativeKeywords");
        withoutTwo.Remove("needSignals");
        using var missing = await SendAsync(
            client, HttpMethod.Put, $"{icpRoot}/approve",
            new { proposalId, proposalVersion = version, profile = withoutTwo }, csrf);
        var missingProblem = await missing.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        AssertProblemJson(missing);
        var errors = missingProblem.GetProperty("errors");
        Assert.True(errors.TryGetProperty("profile.negativeKeywords", out _));
        Assert.True(errors.TryGetProperty("profile.needSignals", out _));

        using var userEdits = await SendAsync(
            client, HttpMethod.Put, $"{icpRoot}/approve",
            new { proposalId, proposalVersion = version, profile = ProfileBody(), userEdits = new { } }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, userEdits.StatusCode);
        AssertProblemJson(userEdits);

        using var badCountry = await SendAsync(
            client, HttpMethod.Put, $"{icpRoot}/approve",
            new { proposalId, proposalVersion = version, profile = ProfileBody(countries: ["ZZ"]) }, csrf);
        var badCountryProblem = await badCountry.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.BadRequest, badCountry.StatusCode);
        Assert.True(badCountryProblem.GetProperty("errors").TryGetProperty("profile.countries", out _));

        using var badPlatform = await SendAsync(
            client, HttpMethod.Put, $"{icpRoot}/approve",
            new { proposalId, proposalVersion = version, profile = ProfileBody(platforms: ["Telepathy"]) }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, badPlatform.StatusCode);
        AssertProblemJson(badPlatform);
    }

    [Fact]
    public async Task AiProposalModeReturnsAMockMarkedProposalWithProvenance()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateApiClient(Guid.NewGuid());
        var csrf = await GetCsrfTokenAsync(client);
        var campaignId = await CreateCampaignAsync(client, csrf);

        using var response = await SendAsync(
            client, HttpMethod.Post, $"/api/v1/campaigns/{campaignId}/icp/propose", new { mode = "Ai" }, csrf);
        var proposal = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("Ai", proposal.GetProperty("mode").GetString());
        Assert.True(proposal.GetProperty("isMock").GetBoolean());
        Assert.Equal("mock", proposal.GetProperty("provider").GetString());
        Assert.False(string.IsNullOrWhiteSpace(proposal.GetProperty("model").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(proposal.GetProperty("promptVersion").GetString()));
        AssertHasAllProfileArrays(proposal.GetProperty("profile"));
        Assert.NotEmpty(proposal.GetProperty("profile").GetProperty("positiveKeywords").EnumerateArray());

        using var invalidMode = await SendAsync(
            client, HttpMethod.Post, $"/api/v1/campaigns/{campaignId}/icp/propose", new { mode = "Telepathy" }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, invalidMode.StatusCode);
        AssertProblemJson(invalidMode);
    }

    [Fact]
    public async Task AiProviderFailureReturnsASafe503WithoutInternalCodes()
    {
        await using var factory = new ApiWebApplicationFactory(services =>
        {
            var llm = NewMockLlm();
            llm.EnqueueFailure(new LlmProviderException(LlmFailureKind.Authentication));
            services.RemoveAll<ILlmProvider>();
            services.AddSingleton<ILlmProvider>(llm);
        });
        using var client = factory.CreateApiClient(Guid.NewGuid());
        var csrf = await GetCsrfTokenAsync(client);
        var campaignId = await CreateCampaignAsync(client, csrf);

        using var response = await SendAsync(
            client, HttpMethod.Post, $"/api/v1/campaigns/{campaignId}/icp/propose", new { mode = "Ai" }, csrf);
        var raw = await response.Content.ReadAsStringAsync();
        var problem = JsonDocument.Parse(raw).RootElement;

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        AssertProblemJson(response);
        Assert.Equal("urn:leaddiscovery:problem:service-unavailable", problem.GetProperty("type").GetString());
        Assert.True(problem.TryGetProperty("traceId", out _));
        Assert.DoesNotContain("llm_", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("authentication", raw, StringComparison.OrdinalIgnoreCase);

        using var afterFailure = await client.GetAsync($"/api/v1/campaigns/{campaignId}/icp");
        await AssertHiddenNotFoundAsync(afterFailure);
    }

    [Fact]
    public async Task ResearchJobStartAndGetUseContractShapes()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateApiClient(Guid.NewGuid());
        var csrf = await GetCsrfTokenAsync(client);
        var campaignId = await CreateCampaignAsync(client, csrf);
        var root = $"/api/v1/campaigns/{campaignId}/research-jobs";

        using var start = await SendAsync(
            client, HttpMethod.Post, root, new { sources = TwoSources }, csrf);
        var job = await start.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Accepted, start.StatusCode);
        var jobId = job.GetProperty("id").GetGuid();
        Assert.EndsWith($"{root}/{jobId}", start.Headers.Location?.OriginalString);
        Assert.Equal("Queued", job.GetProperty("status").GetString());
        Assert.Equal(0, job.GetProperty("progress").GetInt32());
        Assert.Equal(JsonValueKind.Null, job.GetProperty("error").ValueKind);
        Assert.True(job.GetProperty("isMock").GetBoolean());
        Assert.Equal(
            ["LinkedIn", "CompanyWebsite"],
            job.GetProperty("sources").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal(JsonValueKind.Null, job.GetProperty("startedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, job.GetProperty("finishedAt").ValueKind);

        using var get = await client.GetAsync($"{root}/{jobId}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);

        using var empty = await SendAsync(client, HttpMethod.Post, root, new { sources = Array.Empty<string>() }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        AssertProblemJson(empty);

        using var unknown = await SendAsync(client, HttpMethod.Post, root, new { sources = UnknownSource }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        AssertProblemJson(unknown);

        using var campaignSummary = await client.GetAsync($"/api/v1/campaigns/{campaignId}");
        var summary = await campaignSummary.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(summary.GetProperty("containsMockData").GetBoolean());
    }

    [Fact]
    public async Task AnotherUsersCampaignAndNestedResourcesReturnTheSameHidden404()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var owner = factory.CreateApiClient(Guid.NewGuid());
        var ownerCsrf = await GetCsrfTokenAsync(owner);
        var campaignId = await CreateCampaignAsync(owner, ownerCsrf);
        var root = $"/api/v1/campaigns/{campaignId}";
        using var propose = await SendAsync(owner, HttpMethod.Post, $"{root}/icp/propose", new { mode = "Manual" }, ownerCsrf);
        var proposalId = (await propose.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("proposalId").GetGuid();
        using var job = await SendAsync(
            owner, HttpMethod.Post, $"{root}/research-jobs", new { sources = MockSource }, ownerCsrf);
        var jobId = (await job.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var intruder = factory.CreateApiClient(Guid.NewGuid());
        var intruderCsrf = await GetCsrfTokenAsync(intruder);
        var unknown = Guid.NewGuid();

        foreach (var response in new[]
        {
            await SendAsync(intruder, HttpMethod.Post, $"{root}/icp/propose", new { mode = "Manual" }, intruderCsrf),
            await intruder.GetAsync($"{root}/icp"),
            await intruder.GetAsync($"{root}/icp/proposals/{proposalId}"),
            await SendAsync(
                intruder, HttpMethod.Put, $"{root}/icp/approve",
                new { proposalId, proposalVersion = "x", profile = ProfileBody() }, intruderCsrf),
            await SendAsync(intruder, HttpMethod.Post, $"{root}/research-jobs", new { sources = MockSource }, intruderCsrf),
            await intruder.GetAsync($"{root}/research-jobs/{jobId}"),
            await intruder.GetAsync($"{root}/leads"),
            await intruder.GetAsync($"{root}/leads/{unknown}"),
            await intruder.GetAsync($"/api/v1/campaigns/{unknown}/icp"),
            await intruder.GetAsync($"/api/v1/campaigns/{unknown}/leads")
        })
        {
            using (response)
                await AssertHiddenNotFoundAsync(response);
        }
    }

    [Fact]
    public async Task CampaignLeadListAndDetailUseContractShapesAndNeverExposeInternalFields()
    {
        await using var factory = new ApiWebApplicationFactory();
        var userId = Guid.NewGuid();
        using var client = factory.CreateApiClient(userId);
        var csrf = await GetCsrfTokenAsync(client);
        var campaignId = await CreateCampaignAsync(client, csrf);
        Guid leadId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var service = LeadsFor(db, userId);
            var warm = await service.PersistAsync(
                Ingest(
                    campaignId,
                    Candidate("internal-id-777", "Alpha Ltd"),
                    Analysis([
                        Metric(AnalysisCriterion.PurchaseIntent, 80, "ev-1"),
                        Metric(AnalysisCriterion.ProductFit, 60, "ev-2")
                    ])),
                CancellationToken.None);
            leadId = warm.Candidate.Id;
            await service.PersistAsync(
                Ingest(campaignId, Candidate("two", "Beta Ltd", industry: "Banking", location: "Berlin, DE")),
                CancellationToken.None);
        }

        using var list = await client.GetAsync($"/api/v1/campaigns/{campaignId}/leads");
        var page = await list.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.True(new HashSet<string>(["items", "page", "pageSize", "totalCount", "facets"])
            .SetEquals(page.EnumerateObject().Select(property => property.Name)));
        Assert.Equal(2, page.GetProperty("totalCount").GetInt64());
        var first = page.GetProperty("items")[0];
        Assert.Equal(leadId, first.GetProperty("leadId").GetGuid());
        Assert.Equal("Mock", first.GetProperty("candidate").GetProperty("sourceType").GetString());
        Assert.True(first.GetProperty("candidate").GetProperty("isMock").GetBoolean());
        Assert.Equal("Warm", first.GetProperty("score").GetProperty("category").GetString());
        Assert.Equal(JsonValueKind.Null, page.GetProperty("items")[1].GetProperty("score").ValueKind);
        Assert.Equal(1, page.GetProperty("facets").GetProperty("platforms").GetArrayLength());

        using var filtered = await client.GetAsync(
            $"/api/v1/campaigns/{campaignId}/leads?category=Warm&category=Hot&platform=Mock&minScore=50&sort=score_asc&q=alpha&industry=Financial%20Services");
        var filteredPage = await filtered.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, filtered.StatusCode);
        Assert.Equal(1, filteredPage.GetProperty("totalCount").GetInt64());
        Assert.Equal(2, filteredPage.GetProperty("facets").GetProperty("industries").GetArrayLength());

        using var detail = await client.GetAsync($"/api/v1/campaigns/{campaignId}/leads/{leadId}");
        var detailBody = await detail.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Equal(campaignId, detailBody.GetProperty("campaignId").GetGuid());
        Assert.Equal("NeedsReview", detailBody.GetProperty("prefilter").GetProperty("decision").GetString());
        var analysis = detailBody.GetProperty("analysis");
        Assert.True(analysis.GetProperty("isMock").GetBoolean());
        Assert.Equal("deterministic-mock", analysis.GetProperty("provider").GetString());
        Assert.Contains(
            analysis.GetProperty("metrics").EnumerateArray(),
            metric => metric.GetProperty("criterion").GetString() == "purchase_intent"
                && metric.GetProperty("value").GetInt32() == 80);
        Assert.Contains(
            analysis.GetProperty("metrics").EnumerateArray(),
            metric => metric.GetProperty("criterion").GetString() == "need_signal"
                && metric.GetProperty("value").ValueKind == JsonValueKind.Null);
        var score = detailBody.GetProperty("score");
        Assert.Equal("b2b-v1", score.GetProperty("weightVersion").GetString());
        Assert.Equal(9, score.GetProperty("breakdown").GetArrayLength());

        foreach (var body in new[] { page.GetRawText(), detailBody.GetRawText() })
        {
            Assert.DoesNotContain("internal-id-777", body, StringComparison.Ordinal);
            Assert.DoesNotContain("sourceKey", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("sourceExternalId", body, StringComparison.OrdinalIgnoreCase);
        }

        using var campaignSummary = await client.GetAsync($"/api/v1/campaigns/{campaignId}");
        var summary = await campaignSummary.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, summary.GetProperty("leadCount").GetInt32());
        Assert.True(summary.GetProperty("containsMockData").GetBoolean());
    }

    [Theory]
    [InlineData("sort=random")]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    [InlineData("minScore=101")]
    [InlineData("minScore=60&maxScore=40")]
    [InlineData("category=Lukewarm")]
    [InlineData("platform=Telepathy")]
    [InlineData("prefilterDecision=Maybe")]
    public async Task InvalidLeadListQueriesReturnProblemJson400(string query)
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateApiClient(Guid.NewGuid());
        var csrf = await GetCsrfTokenAsync(client);
        var campaignId = await CreateCampaignAsync(client, csrf);

        using var response = await client.GetAsync($"/api/v1/campaigns/{campaignId}/leads?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertProblemJson(response);
    }

    [Fact]
    public void ControllersOnlyDelegateToApplicationServices()
    {
        var controllers = typeof(Program).Assembly.GetTypes()
            .Where(type => type.Namespace == "LeadDiscovery.Web.Controllers.Api"
                && type.Name.EndsWith("Controller", StringComparison.Ordinal))
            .ToArray();

        Assert.NotEmpty(controllers);
        foreach (var dependency in controllers.SelectMany(type => type.GetConstructors())
            .SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType))
        {
            Assert.True(
                dependency.IsInterface
                    && dependency.Namespace is not null
                    && dependency.Namespace.StartsWith("LeadDiscovery.Application", StringComparison.Ordinal)
                    && dependency.Name.EndsWith("Service", StringComparison.Ordinal)
                    || dependency.Name is "IAntiforgery",
                $"Controller dependency {dependency.FullName} is not an Application service.");
        }
    }

    private static Dictionary<string, object> ProfileBody(
        string[]? countries = null,
        string[]? platforms = null) => new()
        {
            ["segments"] = new[] { "Growth-stage finance teams" },
            ["countries"] = countries ?? ["GB"],
            ["industries"] = new[] { "Financial Services" },
            ["subIndustries"] = new[] { "Fintech" },
            ["companySizes"] = new[] { "51-200" },
            ["jobTitles"] = new[] { "CFO" },
            ["interests"] = new[] { "cash visibility" },
            ["positiveKeywords"] = new[] { "cash forecasting" },
            ["negativeKeywords"] = Array.Empty<string>(),
            ["platformSuggestions"] = platforms ?? ["LinkedIn"],
            ["needSignals"] = new[] { "manual cash consolidation" }
        };

    private static void AssertHasAllProfileArrays(JsonElement profile)
    {
        var actual = profile.EnumerateObject().Select(property => property.Name).ToHashSet(StringComparer.Ordinal);
        Assert.True(ProfileKeys.ToHashSet(StringComparer.Ordinal).SetEquals(actual));
        Assert.All(profile.EnumerateObject(), property => Assert.Equal(JsonValueKind.Array, property.Value.ValueKind));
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
            salesModel = "B2B",
            targetIndustries = Array.Empty<string>(),
            notes = (string?)null
        }, csrf);
        var productId = (await product.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var campaign = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/campaigns",
            new { productId, name = "UK finance leaders", description = (string?)null },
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

    private static void AssertProblemJson(HttpResponseMessage response) =>
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

    private static async Task AssertHiddenNotFoundAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        AssertProblemJson(response);
        Assert.Equal("urn:leaddiscovery:problem:not-found", problem.GetProperty("type").GetString());
        Assert.Equal("The requested resource was not found.", problem.GetProperty("detail").GetString());
    }
}
