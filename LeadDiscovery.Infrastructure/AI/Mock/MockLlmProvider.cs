using System.Collections.Concurrent;
using LeadDiscovery.Application.Abstractions.AI;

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
    private readonly Lock _captureGate = new();
    private readonly Queue<LlmRequest> _captured = new();
    private int _captureLimit;

    public string ProviderName => ProviderId;

    public bool IsMock => true;

    /// <summary>Bütçe ve maliyet testleri için her çağrıya yazılan sahte maliyet (USD).</summary>
    public decimal SimulatedCostPerCallUsd { get; set; }

    /// <summary>
    /// Test gözlemi için son istekler. <b>Varsayılan olarak boştur</b>: <see cref="CaptureRequests"/> çağrılmadıkça
    /// hiçbir prompt veya değişken (kullanıcı verisi içerebilir) tutulmaz. Açıkken en fazla sınır kadar son istek
    /// saklanır; yeni istek gelince en eskisi atılır. Kopya döndürür.
    /// </summary>
    public IReadOnlyCollection<LlmRequest> Requests
    {
        get
        {
            lock (_captureGate)
                return _captured.ToArray();
        }
    }

    /// <summary>Test için istek gözlemini açar (üretimde çağrılmaz). <paramref name="maxItems"/> bellekteki üst sınırdır.</summary>
    public MockLlmProvider CaptureRequests(int maxItems = 16)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxItems, 1);
        lock (_captureGate)
            _captureLimit = maxItems;

        return this;
    }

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
        Capture(request);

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

    private void Capture(LlmRequest request)
    {
        lock (_captureGate)
        {
            if (_captureLimit == 0)
                return;

            _captured.Enqueue(request);
            while (_captured.Count > _captureLimit)
                _captured.Dequeue();
        }
    }
}
