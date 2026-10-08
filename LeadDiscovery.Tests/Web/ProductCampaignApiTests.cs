using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace LeadDiscovery.Tests.Web;

public sealed class ProductCampaignApiTests
{
    [Fact]
    public async Task ApiRequestWithoutAuthenticationReturnsProblem401WithoutRedirect()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateApiClient();

        using var response = await client.GetAsync("/api/v1/products");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("urn:leaddiscovery:problem:unauthorized", problem.GetProperty("type").GetString());

        using var postResponse = await client.PostAsJsonAsync("/api/v1/products", ProductBody());
        Assert.Equal(HttpStatusCode.Unauthorized, postResponse.StatusCode);
        Assert.Null(postResponse.Headers.Location);
    }

    [Fact]
    public async Task MutatingRequestWithoutAntiforgeryTokenReturnsProblem400()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateApiClient(Guid.NewGuid());

        using var response = await client.PostAsJsonAsync("/api/v1/products", ProductBody());
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("urn:leaddiscovery:problem:csrf-validation-failed", problem.GetProperty("type").GetString());
    }

    [Fact]
    public async Task ProductAndCampaignCrudUsesContractShapes()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateApiClient(Guid.NewGuid());
        var csrfToken = await GetCsrfTokenAsync(client);

        using var createProduct = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/products",
            ProductBody(),
            csrfToken);
        Assert.Equal(HttpStatusCode.Created, createProduct.StatusCode);
        var product = await createProduct.Content.ReadFromJsonAsync<JsonElement>();
        var productId = product.GetProperty("id").GetGuid();
        Assert.Equal("GB", product.GetProperty("country").GetString());
        Assert.Single(product.GetProperty("targetIndustries").EnumerateArray());

        using var getProduct = await client.GetAsync($"/api/v1/products/{productId}");
        Assert.Equal(HttpStatusCode.OK, getProduct.StatusCode);

        using var updateProduct = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/products/{productId}",
            ProductBody("Treasury Flow Pro"),
            csrfToken);
        Assert.Equal(HttpStatusCode.OK, updateProduct.StatusCode);

        using var createCampaign = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/campaigns",
            new { productId, name = "UK finance leaders", description = (string?)null },
            csrfToken);
        Assert.Equal(HttpStatusCode.Created, createCampaign.StatusCode);
        var campaign = await createCampaign.Content.ReadFromJsonAsync<JsonElement>();
        var campaignId = campaign.GetProperty("id").GetGuid();
        Assert.Equal("Draft", campaign.GetProperty("status").GetString());
        Assert.Equal(0, campaign.GetProperty("leadCount").GetInt32());
        Assert.False(campaign.GetProperty("containsMockData").GetBoolean());

        using var updateCampaign = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/campaigns/{campaignId}",
            new { name = "UK finance decision makers", description = "Q4", status = "Active" },
            csrfToken);
        Assert.Equal(HttpStatusCode.OK, updateCampaign.StatusCode);

        using var listCampaigns = await client.GetAsync("/api/v1/campaigns?page=1&pageSize=20");
        var campaignPage = await listCampaigns.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, campaignPage.GetProperty("totalItems").GetInt64());

        using var deleteCampaign = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/campaigns/{campaignId}",
            null,
            csrfToken);
        Assert.Equal(HttpStatusCode.NoContent, deleteCampaign.StatusCode);

        using var deleteProduct = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/products/{productId}",
            null,
            csrfToken);
        Assert.Equal(HttpStatusCode.NoContent, deleteProduct.StatusCode);
    }

    [Fact]
    public async Task AnotherUsersResourcesReturnTheSame404AsUnknownResources()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var ownerClient = factory.CreateApiClient(Guid.NewGuid());
        var ownerCsrf = await GetCsrfTokenAsync(ownerClient);
        using var create = await SendAsync(
            ownerClient,
            HttpMethod.Post,
            "/api/v1/products",
            ProductBody(),
            ownerCsrf);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var productId = created.GetProperty("id").GetGuid();

        using var otherClient = factory.CreateApiClient(Guid.NewGuid());
        using var foreignResponse = await otherClient.GetAsync($"/api/v1/products/{productId}");
        using var unknownResponse = await otherClient.GetAsync($"/api/v1/products/{Guid.NewGuid()}");
        var foreignProblem = await foreignResponse.Content.ReadAsStringAsync();
        var unknownProblem = await unknownResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, foreignResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownResponse.StatusCode);
        Assert.Contains("urn:leaddiscovery:problem:not-found", foreignProblem, StringComparison.Ordinal);
        Assert.Contains("urn:leaddiscovery:problem:not-found", unknownProblem, StringComparison.Ordinal);

        using var listResponse = await otherClient.GetAsync("/api/v1/products");
        var page = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, page.GetProperty("totalItems").GetInt64());
    }

    [Fact]
    public async Task ValidationUsesCamelCaseFieldNamesAndForeignProductIsHidden()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var ownerClient = factory.CreateApiClient(Guid.NewGuid());
        var ownerCsrf = await GetCsrfTokenAsync(ownerClient);
        using var create = await SendAsync(ownerClient, HttpMethod.Post, "/api/v1/products", ProductBody(), ownerCsrf);
        var productId = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var otherClient = factory.CreateApiClient(Guid.NewGuid());
        var otherCsrf = await GetCsrfTokenAsync(otherClient);
        using var invalid = await SendAsync(
            otherClient,
            HttpMethod.Post,
            "/api/v1/products",
            InvalidProductBody(),
            otherCsrf);
        var validation = await invalid.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.True(validation.GetProperty("errors").TryGetProperty("name", out _));
        Assert.True(validation.GetProperty("errors").TryGetProperty("targetIndustries", out _));

        using var foreignCampaign = await SendAsync(
            otherClient,
            HttpMethod.Post,
            "/api/v1/campaigns",
            new { productId, name = "Hidden owner", description = (string?)null },
            otherCsrf);
        Assert.Equal(HttpStatusCode.NotFound, foreignCampaign.StatusCode);

        using var unknownField = await SendAsync(
            otherClient,
            HttpMethod.Post,
            "/api/v1/products",
            ProductBodyWithUnknownField(),
            otherCsrf);
        var unknownValidation = await unknownField.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.BadRequest, unknownField.StatusCode);
        Assert.Equal(
            "urn:leaddiscovery:problem:validation",
            unknownValidation.GetProperty("type").GetString());
    }

    private static object ProductBody(string name = "Treasury Flow") => new
    {
        name,
        description = "Cash visibility",
        solvedProblem = (string?)null,
        country = "gb",
        region = (string?)null,
        minPrice = 500m,
        maxPrice = 2500m,
        currency = "gbp",
        salesModel = "B2B",
        targetIndustries = new[] { "SaaS", "saas" },
        notes = (string?)null
    };

    private static object InvalidProductBody() => new
    {
        name = " ",
        description = "Cash visibility",
        solvedProblem = (string?)null,
        country = "GB",
        region = (string?)null,
        minPrice = (decimal?)null,
        maxPrice = (decimal?)null,
        currency = (string?)null,
        salesModel = "B2B",
        targetIndustries = (string[]?)null,
        notes = (string?)null
    };

    private static object ProductBodyWithUnknownField() => new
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
        notes = (string?)null,
        unexpected = true
    };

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
