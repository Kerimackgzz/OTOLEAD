namespace LeadDiscovery.Infrastructure.AI;

/// <summary>
/// LLM çağrısı başarısız. <see cref="Exception.Message"/> her zaman <see cref="Kind"/> için sabit ve güvenlidir:
/// ham sağlayıcı metni, istek veya yanıt içeriği taşımaz. Ayrıntı yalnızca <see cref="Exception.InnerException"/>
/// içindedir ve dış API'ye, loga veya kullanıcıya yazılmaz; bu katmandan çıkan tek kimlik <see cref="Code"/>'dur.
/// </summary>
public class LlmProviderException : Exception
{
    public LlmProviderException(LlmFailureKind kind, TimeSpan? retryAfter = null, Exception? innerException = null)
        : this(kind, kind.ToSafeMessage(), retryAfter, innerException)
    {
    }

    protected LlmProviderException(LlmFailureKind kind, string safeMessage, TimeSpan? retryAfter, Exception? innerException)
        : base(safeMessage, innerException)
    {
        Kind = kind;
        RetryAfter = retryAfter is { } wait && wait > TimeSpan.Zero ? wait : null;
    }

    public LlmFailureKind Kind { get; }

    /// <summary>ResearchJob/ProblemDetails için sabit hata kodu (ör. <c>llm_timeout</c>).</summary>
    public string Code => Kind.ToCode();

    public bool IsRetryable => Kind.IsRetryable();

    /// <summary>Sağlayıcı bir bekleme süresi bildirdiyse (ör. HTTP 429 Retry-After).</summary>
    public TimeSpan? RetryAfter { get; }
}
