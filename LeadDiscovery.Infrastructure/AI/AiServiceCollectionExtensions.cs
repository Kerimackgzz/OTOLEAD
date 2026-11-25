using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Usage;
using LeadDiscovery.Infrastructure.AI.Analysis;
using LeadDiscovery.Infrastructure.AI.Mock;
using LeadDiscovery.Infrastructure.AI.OpenAI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace LeadDiscovery.Infrastructure.AI;

public static class AiServiceCollectionExtensions
{
    public const string ProviderSettingName = "Llm:Provider";

    /// <summary>
    /// Uygulamanın tek <see cref="ILlmProvider"/> kaydı. Seçim:
    /// <list type="bullet">
    /// <item><c>Testing</c> ortamında veya <c>Llm:Provider=Mock</c> iken HER ZAMAN mock (testler asla gerçek API çağırmaz).</item>
    /// <item><c>OpenAI:ApiKey</c> doluysa (veya <c>Llm:Provider=OpenAI</c>) OpenAI; anahtar yoksa ve OpenAI açıkça isteniyorsa başlangıçta hata.</item>
    /// <item>Aksi halde deterministik mock (DEMO).</item>
    /// </list>
    /// Her iki durumda sağlayıcı <see cref="ResilientLlmProvider"/> ile sarılır (yeniden deneme, zaman aşımı, provenance denetimi).
    /// </summary>
    public static IServiceCollection AddLlmProvider(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IUsageRecorder, NullUsageRecorder>();
        var options = configuration.GetSection(OpenAiOptions.SectionName).Get<OpenAiOptions>() ?? new OpenAiOptions();
        var useOpenAi = UsesOpenAi(configuration);

        if (useOpenAi && string.IsNullOrWhiteSpace(options.ApiKey))
        {
            throw new InvalidOperationException(
                "Llm:Provider=OpenAI requires OpenAI:ApiKey. Set it with user-secrets (dotnet user-secrets set \"OpenAI:ApiKey\" ...) or the OpenAI__ApiKey environment variable.");
        }

        if (useOpenAi)
        {
            services.AddSingleton<ILlmProvider>(provider =>
            {
                var http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
                {
                    Timeout = TimeSpan.FromSeconds(Math.Max(5, options.RequestTimeoutSeconds))
                };
                var live = new OpenAiLlmProvider(http, options, provider.GetRequiredService<TimeProvider>());
                var resilience = new LlmResilienceOptions
                {
                    PerAttemptTimeout = TimeSpan.FromSeconds(Math.Max(5, options.RequestTimeoutSeconds) + 5)
                };
                return new MeteredLlmProvider(
                    new ResilientLlmProvider(live, resilience, provider.GetService<ILogger<ResilientLlmProvider>>()),
                    provider.GetRequiredService<IUsageRecorder>());
            });
        }
        else
        {
            services.AddSingleton<ILlmProvider>(provider =>
                new MeteredLlmProvider(
                    new ResilientLlmProvider(
                        new MockLlmProvider(provider.GetRequiredService<TimeProvider>()).UseIcpResponder().UseLeadAnalysisResponder(),
                        logger: provider.GetService<ILogger<ResilientLlmProvider>>()),
                    provider.GetRequiredService<IUsageRecorder>()));
        }

        return services;
    }

    /// <summary>True when the configuration selects the real OpenAI provider (see <see cref="AddLlmProvider"/>).</summary>
    public static bool UsesOpenAi(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var options = configuration.GetSection(OpenAiOptions.SectionName).Get<OpenAiOptions>() ?? new OpenAiOptions();
        var requested = configuration[ProviderSettingName];
        var forceMock = RuntimeEnvironment.IsTesting(configuration) || string.Equals(requested, "Mock", StringComparison.OrdinalIgnoreCase);
        return !forceMock
            && (string.Equals(requested, "OpenAI", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrWhiteSpace(options.ApiKey));
    }

    /// <summary>Aday analizi portunu kayıtlı <see cref="ILlmProvider"/> (mock veya OpenAI) üzerinde kurar.</summary>
    public static IServiceCollection AddLeadAnalysis(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<ILeadAnalysisService>(provider => new LeadAnalysisService(provider.GetRequiredService<ILlmProvider>()));
        return services;
    }

    /// <summary>
    /// Aday analizi portunu AÇIKÇA MOCK olarak kaydeder: <see cref="ILeadAnalysisService"/> =
    /// <see cref="LeadAnalysisService"/> üzerinde <see cref="ResilientLlmProvider"/>(<see cref="MockLlmProvider"/>). Kendi
    /// içinde yeterlidir; uygulamanın başka bir <c>ILlmProvider</c> kaydına bağlı değildir ve onu değiştirmez. Her sonuç
    /// <c>isMock = true</c> taşır; canlı LLM çağrısı yapılmaz. Gerçek sağlayıcı eklendiğinde bu çağrının yerine onun kaydı
    /// konur. Program.cs/DI bağlantısı Backend'e (Agent 2) aittir.
    /// </summary>
    public static IServiceCollection AddMockLeadAnalysis(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<ILeadAnalysisService>(provider =>
        {
            var mock = new MockLlmProvider(provider.GetService<TimeProvider>()).UseLeadAnalysisResponder();
            var resilient = new ResilientLlmProvider(mock, logger: provider.GetService<ILogger<ResilientLlmProvider>>());
            return new LeadAnalysisService(resilient);
        });

        return services;
    }
}
