using System.Net.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace LeadDiscovery.Infrastructure.AI;

/// <summary>
/// Herhangi bir <see cref="ILlmProvider"/> etrafında zaman aşımı, yeniden deneme (üstel geri çekilme), iptal ve
/// maliyet sınırı uygulayan dekoratör. Bu katmandan yalnızca <see cref="LlmProviderException"/> (sabit kod ve ileti)
/// veya çağıranın iptali olan <see cref="OperationCanceledException"/> çıkar; adaptörün ham istisnası asla sızmaz.
/// Ayrıca her yanıtın izlenebilirlik bilgisini (provider/model/promptVersion/analysedAt/isMock) denetler.
/// </summary>
public sealed partial class ResilientLlmProvider : ILlmProvider
{
    private readonly ILlmProvider _inner;
    private readonly LlmResilienceOptions _options;
    private readonly ILogger _logger;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    public ResilientLlmProvider(
        ILlmProvider inner,
        LlmResilienceOptions? options = null,
        ILogger<ResilientLlmProvider>? logger = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(inner);
        _inner = inner;
        _options = options ?? new LlmResilienceOptions();
        _options.Validate();
        _logger = logger ?? NullLogger<ResilientLlmProvider>.Instance;
        _delay = delay ?? Task.Delay;
    }

    public string ProviderName => _inner.ProviderName;

    public bool IsMock => _inner.IsMock;

    public async Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            request.Budget?.EnsureAvailable();

            try
            {
                var response = await CallOnceAsync(request, cancellationToken).ConfigureAwait(false);
                request.Budget?.Record(response.EstimatedCostUsd);
                return response;
            }
            catch (LlmProviderException ex) when (ex.IsRetryable && attempt < _options.MaxAttempts)
            {
                var wait = ex.RetryAfter ?? Backoff(attempt);
                LogRetry(request.PromptId, request.PromptVersion, _inner.ProviderName, ex.Code, attempt, _options.MaxAttempts, wait);
                await _delay(wait, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task<LlmResponse> CallOnceAsync(LlmRequest request, CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_options.PerAttemptTimeout);

        LlmResponse? response;
        try
        {
            response = await _inner.CompleteAsync(request, timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // İptal çağırandan değil, deneme başına zaman aşımından geldi.
            throw new LlmProviderException(LlmFailureKind.Timeout);
        }
        catch (LlmProviderException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Adaptörün ham istisnası (ileti sağlayıcı/istek içeriği taşıyabilir) yalnızca iç istisna olarak saklanır.
            throw new LlmProviderException(Classify(ex), innerException: ex);
        }

        EnsureTrustworthyProvenance(request, response);
        return response;
    }

    private void EnsureTrustworthyProvenance(LlmRequest request, LlmResponse? response)
    {
        var provenance = response?.Provenance;
        var expectedPromptVersion = $"{request.PromptId}@{request.PromptVersion}";

        if (provenance is null
            || provenance.IsMock != _inner.IsMock
            || !string.Equals(provenance.PromptVersion, expectedPromptVersion, StringComparison.Ordinal))
        {
            LogProvenanceRejected(request.PromptId, request.PromptVersion, _inner.ProviderName);
            throw new LlmProviderException(LlmFailureKind.InvalidResponse);
        }
    }

    private static LlmFailureKind Classify(Exception exception) => exception switch
    {
        TimeoutException => LlmFailureKind.Timeout,
        HttpRequestException or IOException => LlmFailureKind.Transient,
        _ => LlmFailureKind.ProviderError
    };

    private TimeSpan Backoff(int attempt)
    {
        var milliseconds = _options.InitialBackoff.TotalMilliseconds * Math.Pow(2, attempt - 1);
        return TimeSpan.FromMilliseconds(Math.Min(milliseconds, _options.MaxBackoff.TotalMilliseconds));
    }

    // İleti şablonlarına istek/yanıt metni, değişken veya istisna iletisi eklenmez: yalnızca kimlik ve kodlar.
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning,
        Message = "LLM çağrısı başarısız (prompt={PromptId}@{PromptVersion}, sağlayıcı={Provider}, kod={Code}, deneme={Attempt}/{MaxAttempts}); {Wait} sonra tekrar denenecek.")]
    private partial void LogRetry(string promptId, string promptVersion, string provider, string code, int attempt, int maxAttempts, TimeSpan wait);

    [LoggerMessage(EventId = 2, Level = LogLevel.Error,
        Message = "LLM yanıtının izlenebilirlik bilgisi geçersiz, yanıt reddedildi (prompt={PromptId}@{PromptVersion}, sağlayıcı={Provider}).")]
    private partial void LogProvenanceRejected(string promptId, string promptVersion, string provider);
}
