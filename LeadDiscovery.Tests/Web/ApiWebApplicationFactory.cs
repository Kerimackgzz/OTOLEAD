using System.Net.Http.Headers;
using System.Security.Claims;
using LeadDiscovery.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace LeadDiscovery.Tests.Web;

internal sealed class ApiWebApplicationFactory(
    Action<IServiceCollection>? configureServices = null,
    bool workerEnabled = false)
    : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"api-tests-{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ResearchJobs:Worker:Enabled", workerEnabled ? "true" : "false");
        builder.UseSetting("ResearchJobs:Worker:PollInterval", "00:00:00.050");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<AppDbContext>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));
            configureServices?.Invoke(services);
            services.AddAuthorization(options =>
            {
                var apiAccessPolicy = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .RequireClaim("api-access")
                    .Build();
                options.DefaultPolicy = apiAccessPolicy;
                options.FallbackPolicy = apiAccessPolicy;
            });
        });
    }

    public HttpClient CreateApiClient(Guid? userId = null, bool hasApiAccess = true)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        if (userId is not null)
        {
            var options = Services
                .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(IdentityConstants.ApplicationScheme);
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()),
                new Claim(ClaimTypes.Name, $"test-{userId.Value:N}")
            };
            if (hasApiAccess)
                claims.Add(new Claim("api-access", "true"));
            var principal = new ClaimsPrincipal(
                new ClaimsIdentity(claims, IdentityConstants.ApplicationScheme));
            var now = DateTimeOffset.UtcNow;
            var ticket = new AuthenticationTicket(
                principal,
                new AuthenticationProperties
                {
                    IssuedUtc = now,
                    ExpiresUtc = now.AddHours(1)
                },
                IdentityConstants.ApplicationScheme);
            var value = options.TicketDataFormat.Protect(ticket);
            client.DefaultRequestHeaders.Add("Cookie", $"{options.Cookie.Name}={value}");
        }
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }
}
