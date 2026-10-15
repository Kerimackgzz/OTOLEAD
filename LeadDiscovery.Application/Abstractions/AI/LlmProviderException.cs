namespace LeadDiscovery.Application.Abstractions.AI;

/// <summary>
/// LLM çağrısı başarısız. Sınır dışına çıkan bu istisna <b>hiçbir ham sağlayıcı istisnası, istek veya yanıt içeriği
/// taşımaz</b>: <see cref="Exception.Message"/> her <see cref="Kind"/> için sabittir ve <see cref="Exception.InnerException"/>
/// her zaman null'dır; bu nedenle <c>ToString()</c> ile loglansa bile sızıntı olmaz. <see cref="Code"/> iç tanı kodudur,
/// API sözleşmesi değildir; Backend v1 <c>ResearchJobError</c>/ProblemDetails karşılığını açıkça eşler.
/// </summary>
public class LlmProviderException : Exception
{
    public LlmProviderException(LlmFailureKind kind, TimeSpan? retryAfter = null)
        : this(kind, kind.ToSafeMessage(), retryAfter)
    {
    }

    protected LlmProviderException(LlmFailureKind kind, string safeMessage, TimeSpan? retryAfter)
        : base(safeMessage)
    {
        Kind = kind;
        RetryAfter = retryAfter is { } wait && wait > TimeSpan.Zero ? wait : null;
    }

    public LlmFailureKind Kind { get; }

    /// <summary>İç tanı kodu (ör. <c>llm_timeout</c>). API'ye doğrudan yazılmaz.</summary>
    public string Code => Kind.ToCode();

    public bool IsRetryable => Kind.IsRetryable();

    /// <summary>Sağlayıcı bir bekleme süresi bildirdiyse (ör. HTTP 429 Retry-After).</summary>
    public TimeSpan? RetryAfter { get; }
}
