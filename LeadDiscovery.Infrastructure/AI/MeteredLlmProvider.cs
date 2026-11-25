using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Usage;

namespace LeadDiscovery.Infrastructure.AI;

/// <summary>
/// Her başarılı LLM yanıtının token ve maliyet ölçümünü <see cref="IUsageRecorder"/>'a yazar. Yanıtı değiştirmez;
/// kayıt hatası çağıranı etkilemez. Mock sağlayıcı da kaydedilir (<c>IsMock = true</c>, maliyet 0) ki DEMO'da akış
/// uçtan uca görülebilsin.
/// </summary>
public sealed class MeteredLlmProvider(ILlmProvider inner, IUsageRecorder recorder) : ILlmProvider
{
    public string ProviderName => inner.ProviderName;

    public bool IsMock => inner.IsMock;

    public async Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default)
    {
        var response = await inner.CompleteAsync(request, cancellationToken).ConfigureAwait(false);
        await recorder.RecordAsync(
            new UsageRecord(
                UsageKind.Llm,
                request.PromptId,
                response.Provenance.Provider,
                response.Provenance.Model,
                response.InputTokens,
                response.OutputTokens,
                response.EstimatedCostUsd,
                response.Provenance.IsMock),
            cancellationToken).ConfigureAwait(false);
        return response;
    }
}
