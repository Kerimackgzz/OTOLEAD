using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Research;
using LeadDiscovery.Application.Usage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Infrastructure.Integrations.Search;

public static class WebSearchServiceCollectionExtensions
{
    /// <summary>True when Serper is configured (API key set) and we are not in the Testing environment.</summary>
    public static bool UsesWebSearch(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var options = configuration.GetSection(SerperOptions.SectionName).Get<SerperOptions>() ?? new SerperOptions();
        return !RuntimeEnvironment.IsTesting(configuration) && !string.IsNullOrWhiteSpace(options.ApiKey);
    }

    /// <summary>
    /// Registers the candidate source catalog: the fictional Mock source always, and, only when <c>Serper:ApiKey</c> is
    /// set, LinkedIn/Reddit/company-site/forum discovery through Google search results. Without a key those sources stay
    /// <c>Blocked</c> (never a silent empty result).
    /// </summary>
    public static IServiceCollection AddCandidateSources(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var options = configuration.GetSection(SerperOptions.SectionName).Get<SerperOptions>() ?? new SerperOptions();
        var live = UsesWebSearch(configuration);

        services.AddSingleton(provider => new MockCandidateSource(provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<ICandidateSourceProvider>(provider =>
        {
            IReadOnlyDictionary<SourceType, ICandidateSource>? adapters = null;
            if (live)
            {
                var time = provider.GetRequiredService<TimeProvider>();
                var http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
                {
                    Timeout = TimeSpan.FromSeconds(Math.Max(5, options.RequestTimeoutSeconds))
                };
                var client = new SerperClient(http, options, time, provider.GetService<IUsageRecorder>());
                adapters = new[] { SourceType.LinkedIn, SourceType.Reddit, SourceType.CompanyWebsite, SourceType.IndustryForum }
                    .ToDictionary(type => type, type => (ICandidateSource)new SerperCandidateSource(type, client, options, time));
            }

            return new CandidateSourceProvider(provider.GetRequiredService<MockCandidateSource>(), adapters);
        });

        return services;
    }
}
