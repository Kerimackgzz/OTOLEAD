using System.Net;
using System.Text.RegularExpressions;
using LeadDiscovery.Tests.Infrastructure;
using LeadDiscovery.Web.Workers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Tests.Web;

public sealed partial class PagesEndToEndTests
{
    [Fact]
    public async Task RegisterCreateApproveResearchAndBrowseLeadsOnTheInMemoryStore()
    {
        await using var factory = new AuthWebApplicationFactory();

        await PagesFlow.RunAsync(factory.NewClient, factory.Services.GetRequiredService<ResearchJobWorker>());
    }

    [Fact]
    public async Task UnknownPagesGetAnHtmlNotFoundPageAndUnknownApiPathsGetProblemJson()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var anonymous = factory.NewClient();

        // Anonymous visitors are asked to sign in before anything about the address is revealed.
        using var hidden = await anonymous.GetAsync("/no-such-page");
        Assert.Equal(HttpStatusCode.Redirect, hidden.StatusCode);
        Assert.Equal("/account/login", hidden.Headers.Location?.AbsolutePath);

        using var member = factory.NewClient();
        await PagesFlow.RegisterAsync(member);
        using var page = await member.GetAsync("/no-such-page");
        Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
        Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);

        using var error = await anonymous.GetAsync("/error");
        Assert.Equal(HttpStatusCode.OK, error.StatusCode);
        Assert.Equal("text/html", error.Content.Headers.ContentType?.MediaType);

        using var api = await anonymous.GetAsync("/api/v1/no-such-resource");
        Assert.Equal(HttpStatusCode.Unauthorized, api.StatusCode);
        Assert.Equal("application/problem+json", api.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task CampaignFormsPostToThePageRoutesNotToTheJsonApi()
    {
        // Regression: Api.CampaignsController shares the controller name and has Create/Update actions, so
        // asp-controller/asp-action rendered action="/api/v1/campaigns" and the browser got 415.
        await using var factory = new AuthWebApplicationFactory();
        using var member = factory.NewClient();
        await PagesFlow.RegisterAsync(member);

        Assert.Equal("/campaigns/new", await FormActionAsync(member, "/campaigns/new"));

        using var created = await PagesFlow.PostAsync(member, await FormActionAsync(member, "/campaigns/new"), new()
        {
            ["Name"] = "Form route",
            ["Description"] = "Regression check for the campaign form target",
            ["SalesModel"] = "B2B",
            ["UseIcpProposal"] = "false"
        }, tokenPage: "/campaigns/new");
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var icp = created.Headers.Location!.OriginalString;
        Assert.Matches("^/campaigns/[0-9a-f-]{36}/icp$", icp);

        var edit = icp[..^"/icp".Length] + "/edit";
        Assert.Equal(edit, await FormActionAsync(member, edit));
    }

    private static async Task<string> FormActionAsync(HttpClient client, string page)
    {
        using var response = await client.GetAsync(page);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var match = ProductFormPattern().Match(await response.Content.ReadAsStringAsync());
        Assert.True(match.Success, $"No product form found on {page}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    [GeneratedRegex("<form[^>]*data-busy-form[^>]*action=\"([^\"]+)\"")]
    private static partial Regex ProductFormPattern();

    [Fact]
    public void PageControllersDependOnlyOnPresentersAndTheAccountService()
    {
        var controllers = typeof(Program).Assembly.GetTypes()
            .Where(type => type.Namespace == "LeadDiscovery.Web.Controllers" && type.Name.EndsWith("Controller", StringComparison.Ordinal))
            .ToArray();

        Assert.NotEmpty(controllers);
        foreach (var dependency in controllers.SelectMany(type => type.GetConstructors())
            .SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType))
        {
            Assert.True(
                dependency.Name is "WorkspacePresenter" or "LeadWorkspacePresenter" or "UsagePresenter" or "IAccountService",
                $"Page controller dependency {dependency.FullName} is not a presenter or the account service.");
        }
    }
}

public sealed class PagesEndToEndPostgreSqlTests
{
    [Fact]
    public async Task RegisterCreateApproveResearchAndBrowseLeadsOnCiPostgreSql()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();
        if (database is null)
            return;

        await using var factory = new PostgreSqlPagesFactory(database.ConnectionString);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<LeadDiscovery.Infrastructure.Persistence.AppDbContext>()
                .Database.MigrateAsync(CancellationToken.None);
        }

        await PagesFlow.RunAsync(factory.NewClient, factory.Services.GetRequiredService<ResearchJobWorker>());
    }

    /// <summary>The production host on the test's own PostgreSQL database; the worker is driven by the test.</summary>
    private sealed class PostgreSqlPagesFactory(string connectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
            builder.UseSetting("ResearchJobs:Worker:Enabled", "false");
        }

        public HttpClient NewClient() => CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = true
        });
    }
}
