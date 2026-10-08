using System.Collections.Concurrent;

namespace LeadDiscovery.Infrastructure.AI.Mock;

/// <summary>
/// Gerçek API çağrısı yapmayan <see cref="ILlmProvider"/>. İki modda çalışır:
/// 1) Kayıtlı işleyiciler (<see cref="RegisterHandler"/>): prompt kimliğine göre deterministik ÖRNEK çıktı,
/// 2) Test senaryosu kuyruğu (<see cref="EnqueueContent"/>/<see cref="EnqueueFailure"/>/<see cref="EnqueueHang"/>);
///    kuyrukta adım varsa işleyicilerden önce tüketilir.
/// Tüm yanıtlar <c>isMock = true</c>, sağlayıcı, model, tam prompt sürümü ve UTC zaman damgası taşır. Aynı istek
/// aynı içeriği üretir; yalnızca zaman damgası <see cref="TimeProvider"/>'dan gelir.
/// </summary>
public sealed class MockLlmProvider(TimeProvider? time = null) : ILlmProvider
{
    public const string ProviderId = "mock";

    public const string ModelName = "mock-llm-1";

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly ConcurrentQueue<Func<CancellationToken, Task<string>>> _script = new();
    private readonly ConcurrentDictionary<string, Func<LlmRequest, string>> _handlers = new();
    private readonly ConcurrentQueue<LlmRequest> _requests = new();

    public string ProviderName => ProviderId;

    public bool IsMock => true;

    /// <summary>Bütçe ve maliyet testleri için her çağrıya yazılan sahte maliyet (USD).</summary>
    public decimal SimulatedCostPerCallUsd { get; set; }

    /// <summary>Test gözlemi için alınan istekler. Üretimde kullanılmaz; kullanıcı verisi içerebilir.</summary>
    public IReadOnlyCollection<LlmRequest> Requests => _requests;

    public void RegisterHandler(string promptId, Func<LlmRequest, string> handler) => _handlers[promptId] = handler;

    public void EnqueueContent(string content) => _script.Enqueue(_ => Task.FromResult(content));

    public void EnqueueFailure(LlmProviderException exception) => _script.Enqueue(_ => throw exception);

    /// <summary>İptal edilene kadar bekler; zaman aşımı davranışını test etmek içindir.</summary>
    public void EnqueueHang() => _script.Enqueue(async cancellationToken =>
    {
        await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
        return string.Empty;
    });

    public async Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        _requests.Enqueue(request);

        string content;
        if (_script.TryDequeue(out var step))
            content = await step(cancellationToken).ConfigureAwait(false);
        else if (_handlers.TryGetValue(request.PromptId, out var handler))
            content = handler(request);
        else
            throw new LlmProviderException(LlmFailureKind.InvalidRequest);

        return new LlmResponse
        {
            Content = content,
            Provenance = new AiProvenance(
                ProviderId,
                ModelName,
                $"{request.PromptId}@{request.PromptVersion}",
                isMock: true,
                _time.GetUtcNow()),
            InputTokens = (request.SystemPrompt.Length + request.UserPrompt.Length) / 4,
            OutputTokens = content.Length / 4,
            EstimatedCostUsd = SimulatedCostPerCallUsd,
            FinishReason = "stop"
        };
    }
}
