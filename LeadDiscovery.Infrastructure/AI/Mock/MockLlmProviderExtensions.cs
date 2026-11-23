using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Infrastructure.AI.Prompts;

namespace LeadDiscovery.Infrastructure.AI.Mock;

public static class MockLlmProviderExtensions
{
    /// <summary><c>icp.generate</c> için deterministik, açıkça [ÖRNEK/MOCK] etiketli yanıtlayıcıyı kaydeder.</summary>
    public static MockLlmProvider UseIcpResponder(this MockLlmProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        provider.RegisterHandler(IcpPromptV1.Id, MockIcpResponder.Respond);
        return provider;
    }

    /// <summary><c>lead.analyze</c> ve <c>lead.analyze.batch</c> için deterministik, açıkça [ÖRNEK/MOCK] etiketli yanıtlayıcıyı kaydeder.</summary>
    public static MockLlmProvider UseLeadAnalysisResponder(this MockLlmProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        provider.RegisterHandler(LeadAnalyzePromptV1.Id, MockLeadAnalysisResponder.Respond);
        provider.RegisterHandler(LeadAnalyzeBatchPromptV1.Id, MockLeadAnalysisBatchResponder.Respond);
        return provider;
    }
}
