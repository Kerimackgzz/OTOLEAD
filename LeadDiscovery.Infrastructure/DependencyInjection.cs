using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Icp;
using LeadDiscovery.Application.Abstractions.Persistence;
using LeadDiscovery.Application.Account;
using LeadDiscovery.Application.Campaigns;
using LeadDiscovery.Application.Icp;
using LeadDiscovery.Application.Leads;
using LeadDiscovery.Application.Products;
using LeadDiscovery.Application.Research;
using LeadDiscovery.Application.Usage;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Icp;
using LeadDiscovery.Infrastructure.AI.Mock;
using LeadDiscovery.Infrastructure.Identity;
using LeadDiscovery.Infrastructure.Integrations;
using LeadDiscovery.Infrastructure.Integrations.Search;
using LeadDiscovery.Infrastructure.Persistence;
using LeadDiscovery.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace LeadDiscovery.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' is required. Use environment variables or user-secrets for credentials.");

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ICampaignRepository, CampaignRepository>();
        services.AddScoped<IIcpRepository, IcpRepository>();
        services.AddScoped<IResearchJobRepository, ResearchJobRepository>();
        services.AddScoped<IResearchJobDispatcher, ResearchJobDispatcher>();
        services.AddScoped<ILeadRepository, LeadRepository>();
        services.AddSingleton<IUsageRecorder, DbUsageRecorder>();
        services.AddScoped<IUsageReportRepository, UsageReportRepository>();

        services.AddScoped<IAccountService, IdentityAccountService>();
        services.AddAiAndSources(configuration);

        services
            .AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
            {
                options.SignIn.RequireConfirmedAccount = false;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 10;
                options.Password.RequireNonAlphanumeric = true;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        return services;
    }

    /// <summary>
    /// DEMO wiring (INTEG-01): a deterministic mock LLM behind the real ICP suggestion service, and a candidate
    /// source catalog whose only working entry is the fictional mock source. No live LLM or platform is configured;
    /// replacing these registrations is how a real provider is connected later.
    /// </summary>
    public static IServiceCollection AddMockAiAndSources(this IServiceCollection services) =>
        services.AddAiAndSources(new ConfigurationBuilder().Build());

    /// <summary>
    /// The LLM is chosen by configuration (<see cref="AiServiceCollectionExtensions.AddLlmProvider"/>): the mock by
    /// default, OpenAI when <c>OpenAI:ApiKey</c> is set (never in the Testing environment). ICP suggestion and lead
    /// analysis share that one provider. Candidate sources stay mock: the only working one is the fictional source.
    /// </summary>
    public static IServiceCollection AddAiAndSources(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddLlmProvider(configuration);
        services.AddSingleton<IIcpSuggestionService, IcpSuggestionService>();
        services.AddLeadAnalysis();
        services.AddCandidateSources(configuration);
        services.AddSingleton(new LiveDataStatus(
            AiServiceCollectionExtensions.UsesOpenAi(configuration),
            WebSearchServiceCollectionExtensions.UsesWebSearch(configuration)));
        return services;
    }
}
