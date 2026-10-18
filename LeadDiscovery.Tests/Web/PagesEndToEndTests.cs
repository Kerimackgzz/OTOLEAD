using System.Net;
using LeadDiscovery.Web.Workers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Tests.Web;

public sealed class PagesEndToEndTests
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
                dependency.Name is "WorkspacePresenter" or "LeadWorkspacePresenter" or "IAccountService",
                $"Page controller dependency {dependency.FullName} is not a presenter or the account service.");
        }
    }
}

[CollectionDefinition(Name)]
public sealed class PostgreSqlJobsGroup
{
    /// <summary>The research queue is shared database state: only one PostgreSQL test may own queued jobs at a time.</summary>
    public const string Name = "PostgreSqlJobs";
}

[Collection(PostgreSqlJobsGroup.Name)]
public sealed class PagesEndToEndPostgreSqlTests
{
    [Fact]
    public async Task RegisterCreateApproveResearchAndBrowseLeadsOnCiPostgreSql()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            return;

        await using var factory = new PostgreSqlPagesFactory();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<LeadDiscovery.Infrastructure.Persistence.AppDbContext>()
                .Database.MigrateAsync(CancellationToken.None);
        }

        await PagesFlow.RunAsync(factory.NewClient, factory.Services.GetRequiredService<ResearchJobWorker>());
    }

    /// <summary>The production host on the configured PostgreSQL connection; the worker is driven by the test.</summary>
    private sealed class PostgreSqlPagesFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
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
