namespace LeadDiscovery.Application.Abstractions.AI;

/// <summary>
/// LLM çağrısının tipli başarısızlık türleri. Her tür sabit bir iç tanı kodu (<see cref="LlmFailureKindExtensions.ToCode"/>),
/// sabit bir güvenli ileti ve yeniden denenebilirlik bilgisine sahiptir; ham sağlayıcı metni bu modelin hiçbir yerinde
/// taşınmaz. Kodlar <b>API sözleşmesi değildir</b>: ResearchJob/ProblemDetails değerlerini Backend açık bir eşlemeyle üretir.
/// </summary>
public enum LlmFailureKind
{
    Timeout,
    RateLimited,
    Transient,
    InvalidRequest,
    Authentication,
    BudgetExceeded,

    /// <summary>Yanıt alındı ama JSON değil, şemaya uymuyor ya da izlenebilirlik bilgisi eksik.</summary>
    InvalidResponse,

    /// <summary>Sınıflandırılamayan sağlayıcı/adaptör hatası. Yeniden denenmez.</summary>
    ProviderError
}

public static class LlmFailureKindExtensions
{
    /// <summary>İç tanı/log kodu. Kararlıdır ama API'ye doğrudan yazılmaz; v1 hata kodlarıyla eşleme Backend'indir.</summary>
    public static string ToCode(this LlmFailureKind kind) => kind switch
    {
        LlmFailureKind.Timeout => "llm_timeout",
        LlmFailureKind.RateLimited => "llm_rate_limited",
        LlmFailureKind.Transient => "llm_transient",
        LlmFailureKind.InvalidRequest => "llm_invalid_request",
        LlmFailureKind.Authentication => "llm_authentication",
        LlmFailureKind.BudgetExceeded => "llm_budget_exceeded",
        LlmFailureKind.InvalidResponse => "llm_invalid_response",
        LlmFailureKind.ProviderError => "llm_provider_error",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    public static bool IsRetryable(this LlmFailureKind kind) =>
        kind is LlmFailureKind.Timeout or LlmFailureKind.RateLimited or LlmFailureKind.Transient;

    /// <summary>Kullanıcıya veya loga güvenle yazılabilen sabit ileti; sağlayıcıdan gelen metin içermez.</summary>
    internal static string ToSafeMessage(this LlmFailureKind kind) => kind switch
    {
        LlmFailureKind.Timeout => "LLM isteği zaman aşımına uğradı.",
        LlmFailureKind.RateLimited => "LLM sağlayıcısı istek sınırına ulaştı.",
        LlmFailureKind.Transient => "LLM sağlayıcısına geçici olarak ulaşılamadı.",
        LlmFailureKind.InvalidRequest => "LLM isteği sağlayıcı tarafından kabul edilmedi.",
        LlmFailureKind.Authentication => "LLM sağlayıcısı kimlik doğrulamasını reddetti.",
        LlmFailureKind.BudgetExceeded => "LLM maliyet sınırına ulaşıldı.",
        LlmFailureKind.InvalidResponse => "LLM yanıtı geçerli değil.",
        LlmFailureKind.ProviderError => "LLM sağlayıcısında beklenmeyen bir hata oluştu.",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };
}
