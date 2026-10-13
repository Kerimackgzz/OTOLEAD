namespace LeadDiscovery.Application.Abstractions.AI.Sources;

public enum SourceFailureKind
{
    /// <summary>Kaynak için erişim yapılandırılmamış (kimlik bilgisi/adaptör yok).</summary>
    NotConfigured,

    /// <summary>İzin/onay yok ya da erişim engelli. Platformun izin vermediği erişim denenmez.</summary>
    PermissionDenied,

    RateLimited,

    Timeout,

    Transient
}

/// <summary>
/// Kaynak kullanılamıyor. <b>Boş sonuç değildir</b>: v1 §7.2 gereği kimlik/izin yoksa araştırma işi
/// <c>Blocked</c> olur ve "aday bulunamadı" ile karıştırılmaz. <see cref="Exception.Message"/> her tür için sabittir;
/// ham sağlayıcı metni, URL veya iç istisna taşımaz. <see cref="Code"/> iç tanı kodudur, API sözleşmesi değildir.
/// </summary>
public sealed class SourceUnavailableException : Exception
{
    public SourceUnavailableException(SourceType sourceType, SourceFailureKind kind, TimeSpan? retryAfter = null)
        : base(SafeMessage(kind))
    {
        SourceType = sourceType;
        Kind = kind;
        RetryAfter = retryAfter is { } wait && wait > TimeSpan.Zero ? wait : null;
    }

    public SourceType SourceType { get; }

    public SourceFailureKind Kind { get; }

    /// <summary>İç tanı kodu. v1 <c>ResearchJobError.code</c> eşlemesi Backend'indir (öneri raporda).</summary>
    public string Code => Kind switch
    {
        SourceFailureKind.NotConfigured => "source_not_configured",
        SourceFailureKind.PermissionDenied => "source_permission_denied",
        SourceFailureKind.RateLimited => "source_rate_limited",
        SourceFailureKind.Timeout => "source_timeout",
        SourceFailureKind.Transient => "source_transient",
        _ => throw new InvalidOperationException("Bilinmeyen kaynak hata türü.")
    };

    public bool IsRetryable => Kind is SourceFailureKind.RateLimited or SourceFailureKind.Timeout or SourceFailureKind.Transient;

    /// <summary>Kimlik bilgisi/izin yok: araştırma işi <c>Blocked</c> olmalıdır, başarısız ya da boş-başarılı değil.</summary>
    public bool IsBlocking => Kind is SourceFailureKind.NotConfigured or SourceFailureKind.PermissionDenied;

    public TimeSpan? RetryAfter { get; }

    private static string SafeMessage(SourceFailureKind kind) => kind switch
    {
        SourceFailureKind.NotConfigured => "İstenen kaynak yapılandırılmamış.",
        SourceFailureKind.PermissionDenied => "İstenen kaynak için erişim izni yok.",
        SourceFailureKind.RateLimited => "Kaynak istek sınırına ulaştı.",
        SourceFailureKind.Timeout => "Kaynak zamanında yanıt vermedi.",
        SourceFailureKind.Transient => "Kaynağa geçici olarak ulaşılamadı.",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };
}

/// <summary>
/// Sayfalama imleci bozuk ya da farklı bir sorgudan/kaynaktan geldi. İleti sabittir; imleç değeri yansıtılmaz.
/// </summary>
public sealed class InvalidSourceCursorException() : ArgumentException("Geçersiz sayfalama imleci.", "cursor");
