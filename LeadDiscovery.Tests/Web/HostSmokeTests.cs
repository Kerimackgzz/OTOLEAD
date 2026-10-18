using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LeadDiscovery.Tests.Web;

public sealed class HostSmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public HostSmokeTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting(
                "ConnectionStrings:DefaultConnection",
                "Host=localhost;Port=5432;Database=leaddiscovery_tests;Username=postgres;Password=postgres");

            // This test proves the host starts without a database; Development turns startup migration on.
            builder.UseSetting("Database:MigrateOnStartup", "false");
        });
    }

    [Fact]
    public async Task HealthEndpointStartsTheHostAndAllowsAnonymousAccess()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }
}
