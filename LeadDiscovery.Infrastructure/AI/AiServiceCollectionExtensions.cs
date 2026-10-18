using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Infrastructure.AI.Analysis;
using LeadDiscovery.Infrastructure.AI.Mock;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LeadDiscovery.Infrastructure.AI;

public static class AiServiceCollectionExtensions
{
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
