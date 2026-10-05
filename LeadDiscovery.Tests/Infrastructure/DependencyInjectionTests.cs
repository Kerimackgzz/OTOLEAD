using LeadDiscovery.Application.Abstractions.Persistence;
using LeadDiscovery.Infrastructure;
using LeadDiscovery.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Tests.Infrastructure;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void InfrastructureRegistrationResolvesIdentityDbContextAndUnitOfWork()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Host=localhost;Port=5432;Database=leaddiscovery_tests;Username=postgres;Password=postgres"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);

        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        using var scope = provider.CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        Assert.Same(dbContext, unitOfWork);
        Assert.NotNull(userManager);
        Assert.Contains("Npgsql", dbContext.Database.ProviderName, StringComparison.Ordinal);
        Assert.Contains(
            dbContext.Database.GetMigrations(),
            migration => migration.EndsWith("_InitialIdentity", StringComparison.Ordinal));
    }
}
