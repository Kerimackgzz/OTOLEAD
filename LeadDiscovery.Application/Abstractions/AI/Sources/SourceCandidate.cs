using System.Text.Json.Serialization;

namespace LeadDiscovery.Application.Abstractions.AI.Sources;

// NOT (Agent 4): Kaynak adaptörünün Application'a verdiği aday biçimi (docs/api-contracts/v1.md §8.1 alanları).
// Bu tip kalıcılık/deduplikasyon içindir ve doğrudan API'ye yazılmaz: SourceExternalId ve SourceKey v1'de
// ASLA yayımlanmaz (§8.1, §13). Public DTO'yu Backend ayrıca üretir.

public enum PublicSignalKind
{
    Post,
    Profile,
    CompanyPage,
    JobPosting,
    Other
}

/// <summary>
/// Aday hakkında herkese açık tek sinyal. API v1 <c>publicSignals</c> yalnızca <see cref="Text"/> değerlerini
/// yayımlar; tür, bağlantı ve gözlem zamanı kalıcı <c>LeadSignal</c> kaydı ve kanıt üretimi içindir.
/// </summary>
public sealed record PublicSignal
{
    public required PublicSignalKind Kind { get; init; }

    public required string Text { get; init; }

    /// <summary>Yalnızca mutlak <c>http</c>/<c>https</c> bağlantısı.</summary>
    public string? SourceUrl { get; init; }

    /// <summary>Kaynak güvenilir bir gözlem zamanı vermiyorsa null; verilirse UTC.</summary>
    public DateTimeOffset? ObservedAt { get; init; }
}

public sealed record SourceCandidate
{
    public required SourceType SourceType { get; init; }

    /// <summary>
    /// Kaynağın kendi kimliği. Yalnızca kalıcılık/deduplikasyon içindir; dış API'ye açılmaz. Savunma derinliği olarak
    /// <c>[JsonIgnore]</c>'dur: bu tip yanlışlıkla serileştirilse bile kimlik sızmaz. Backend özelliği doğrudan okur.
    /// System.Text.Json <c>required</c> + <c>[JsonIgnore]</c> birlikteliğini desteklemediği için <c>required</c> değildir;
    /// boş kimliği <c>SourceCandidateRules</c> reddeder.
    /// </summary>
    [JsonIgnore]
    public string SourceExternalId { get; init; } = string.Empty;

    /// <summary>Yalnızca mutlak <c>http</c>/<c>https</c> bağlantısı.</summary>
    public string? SourceUrl { get; init; }

    public required string DisplayName { get; init; }

    public string? CompanyName { get; init; }

    public string? JobTitle { get; init; }

    public string? Location { get; init; }

    public string? Industry { get; init; }

    public string? CompanySizeBand { get; init; }

    public IReadOnlyList<PublicSignal> PublicSignals { get; init; } = [];

    /// <summary>UTC toplama zamanı.</summary>
    public required DateTimeOffset CollectedAt { get; init; }

    /// <summary>Mock kaynak çıktısı true olmak zorundadır; gerçek aday olarak sunulamaz.</summary>
    public required bool IsMock { get; init; }

    /// <summary>
    /// Deduplikasyon anahtarı (<c>{SourceType}:{SourceExternalId}</c>). Yalnızca kalıcılık içindir; serileştirmeye
    /// katılmaz ve dış API'ye açılmaz (v1 §13).
    /// </summary>
    [JsonIgnore]
    public string SourceKey => $"{SourceType}:{SourceExternalId}";
}
