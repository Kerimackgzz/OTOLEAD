namespace LeadDiscovery.Web.ViewModels.Adapters;

// Bu dosya docs/api-contracts/v1.md (main'e birleşmiş v1 sözleşmesi) alanlarının FRONTEND'e ait yerel yansımasıdır.
// Sözleşme sahibi Agent 2'dir; buradaki tipler Application DTO'larının yerine geçmez. Sözleşme değişirse (docs/.../v1.md §15)
// yalnızca bu dosya ve mapper'lar güncellenir; V1ContractConformanceTests enum ve alan kümelerini v1.md ile karşılaştırır.
//
// Kurallar (v1 §1, §3.2, §13):
// - JSON adlandırması camelCase (System.Text.Json web varsayılanları); kimlikler GUID dizgesidir ve arayüzde OPAK kabul edilir.
// - Enum'lar büyük/küçük harfe duyarlı sabit İngilizce dizgelerdir; bilinmeyen değerler uydurma anlam kazanmaz.
// - `isMock` yalnızca sağlayıcı/araştırma çıktılarında bulunur (ICP önerisi/onayı, aday, analiz, araştırma işi).
//   Product kullanıcı girdisidir ve isMock taşımaz; kampanya özetinde yalnızca `containsMockData` toplamı vardır.
// - sourceExternalId/SourceKey, ham LLM yanıtı ve sağlayıcı hata metni DTO'larda yoktur (v1 §8.1, §13).

// ---- Ortak ----

/// <summary>v1 §3.1 sayfa zarfı.</summary>
public sealed record PageDto<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

/// <summary>v1 §3.2 sabit enum değerleri. Karşılaştırmalar <see cref="StringComparison.Ordinal"/> ile yapılır.</summary>
public static class ContractEnums
{
    public static readonly IReadOnlyList<string> SalesModel = ["B2B", "B2C"];
    public static readonly IReadOnlyList<string> CampaignStatus = ["Draft", "Active", "Paused", "Completed", "Archived"];
    public static readonly IReadOnlyList<string> IcpStatus = ["Proposed", "Approved", "Archived"];
    public static readonly IReadOnlyList<string> IcpProposalMode = ["Manual", "Ai"];
    public static readonly IReadOnlyList<string> IcpStatusSummary = ["None", "Proposed", "Approved"];
    public static readonly IReadOnlyList<string> ResearchJobStatus = ["Queued", "Running", "Completed", "Failed", "Blocked", "Cancelled"];
    public static readonly IReadOnlyList<string> PrefilterDecision = ["Included", "Excluded", "NeedsReview"];
    public static readonly IReadOnlyList<string> LeadCategory = ["Hot", "Warm", "Potential", "Cold", "OutOfScope"];
    public static readonly IReadOnlyList<string> IntentLevel = ["High", "Medium", "Low", "Unknown"];
    public static readonly IReadOnlyList<string> SourceType = ["LinkedIn", "Reddit", "CompanyWebsite", "IndustryForum", "OtherPermitted", "Mock"];

    public static readonly IReadOnlyList<string> AnalysisCriterion =
        ["purchase_intent", "need_signal", "product_fit", "customer_fit", "decision_authority", "price_fit", "interest_fit", "activity", "purchase_timing"];

    public static readonly IReadOnlyList<string> LeadSort = ["score_desc", "score_asc", "date_desc", "name_asc"];
}

// ---- Product (v1 §4) ----

/// <summary>POST/PUT gövdesi: tüm alanlar zorunludur, null verilebilenler açıkça null gönderilir.</summary>
public sealed record ProductWriteDto(
    string Name,                           // 1..200
    string Description,                    // 1..4000
    string? SolvedProblem,                 // null veya en çok 2000
    string? Country,                       // null veya ISO 3166-1 alpha-2
    string? Region,                        // null veya en çok 100
    decimal? MinPrice,                     // null veya >= 0
    decimal? MaxPrice,                     // null veya >= MinPrice
    string? Currency,                      // ISO 4217; fiyat varsa zorunlu
    string SalesModel,                     // B2B | B2C
    IReadOnlyList<string> TargetIndustries,// zorunlu dizi (boş olabilir), büyük/küçük harfe duyarsız tekil
    string? Notes);                        // null veya en çok 4000

/// <summary>Product yanıtı: yazma alanları + kimlik ve zaman damgaları. isMock YOKTUR (kullanıcı girdisi).</summary>
public sealed record ProductDto(
    string Id,
    string Name,
    string Description,
    string? SolvedProblem,
    string? Country,
    string? Region,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? Currency,
    string SalesModel,
    IReadOnlyList<string> TargetIndustries,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

// ---- Campaign (v1 §5) ----

public sealed record ProductSummaryDto(string Id, string Name, string SalesModel, string? Country);

/// <summary>POST /campaigns gövdesi. Yeni kampanya her zaman Draft başlar.</summary>
public sealed record CampaignCreateDto(string ProductId, string Name, string? Description);

public sealed record CampaignSummaryDto(
    string Id,
    string Name,
    string? Description,
    string Status,                  // CampaignStatus
    ProductSummaryDto Product,
    string IcpStatus,               // IcpStatusSummary: None | Proposed | Approved
    int LeadCount,
    bool ContainsMockData,          // yalnızca toplam; kampanyada isMock yoktur
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

// ---- ICP (v1 §6) ----

/// <summary>Normalize ICP profili: on bir dizinin tamamı zorunludur; boş dizi bilinçli boştur, eksik alan geçersizdir.</summary>
public sealed record IcpProfileDto(
    IReadOnlyList<string> Segments,
    IReadOnlyList<string> Countries,             // ISO alpha-2
    IReadOnlyList<string> Industries,
    IReadOnlyList<string> SubIndustries,
    IReadOnlyList<string> CompanySizes,          // yapılandırılmış sabit bantlar
    IReadOnlyList<string> JobTitles,
    IReadOnlyList<string> Interests,
    IReadOnlyList<string> PositiveKeywords,
    IReadOnlyList<string> NegativeKeywords,
    IReadOnlyList<string> PlatformSuggestions,   // SourceType[]
    IReadOnlyList<string> NeedSignals);

/// <summary>POST .../icp/propose gövdesi.</summary>
public sealed record IcpProposeRequestDto(string Mode, string? AdditionalContext);

/// <summary>Önerinin değişmez özgün hâli (propose yanıtı ve GET .../icp/proposals/{proposalId}).</summary>
public sealed record IcpProposalDto(
    string ProposalId,
    string CampaignId,
    string ProposalVersion,         // OPAK eşzamanlılık belirteci: saklanır ve aynen geri gönderilir, ayrıştırılmaz
    int Revision,
    string Status,                  // IcpStatus
    string Mode,                    // IcpProposalMode
    IcpProfileDto Profile,
    string ReasoningSummary,
    string? Provider,               // yalnızca bir sağlayıcı çalıştıysa (Manual önerisinde null)
    string? Model,
    string? PromptVersion,
    bool IsMock,
    DateTimeOffset CreatedAt);

/// <summary>PUT .../icp/approve gövdesi. `userEdits` YOKTUR: tam normalize profil gönderilir.</summary>
public sealed record ApproveIcpRequestDto(string ProposalId, string ProposalVersion, IcpProfileDto Profile);

/// <summary>Başarılı onay yanıtı: tam onaylı profil + yeni sürüm bilgileri.</summary>
public sealed record ApprovedIcpDto(
    string CampaignId,
    string ProposalId,
    string ProposalVersion,
    string ProfileVersion,          // onaylı revizyonun yeni opak belirteci
    int Revision,
    string Status,
    IcpProfileDto Profile,
    bool IsMock,
    DateTimeOffset ApprovedAt);

/// <summary>
/// GET .../icp (v1 §6.3, ADR-019): kampanyanın güncel ICP durumu — TEK DÜZ nesne, yoksa 404. <c>Status</c> <c>Proposed</c> veya
/// <c>Approved</c>'dır; <c>Profile</c> onaylıysa onaylı profildir. <c>ProfileVersion</c> ve <c>ApprovedAt</c> onaya dek null'dır;
/// <c>Provider/Model/PromptVersion</c> öneri bir AI sağlayıcısından gelmediyse null'dır. Özgün öneri
/// <c>GET .../icp/proposals/{proposalId}</c> ile okunur.
/// </summary>
public sealed record CurrentIcpDto(
    string CampaignId,
    string ProposalId,
    string ProposalVersion,
    string? ProfileVersion,
    int Revision,
    string Status,
    string Mode,
    IcpProfileDto Profile,
    string ReasoningSummary,
    string? Provider,
    string? Model,
    string? PromptVersion,
    bool IsMock,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ApprovedAt)
{
    public bool IsApproved => Status == "Approved";
}

// ---- Candidate, evidence, analysis, score (v1 §8) ----

public sealed record CandidateDto(
    string Id,
    string SourceType,
    string? SourceUrl,              // yalnızca mutlak http/https
    string DisplayName,
    string? CompanyName,
    string? JobTitle,
    string? Location,
    string? Industry,
    string? CompanySizeBand,
    IReadOnlyList<string> PublicSignals,
    DateTimeOffset CollectedAt,
    bool IsMock);

public sealed record EvidenceDto(
    string Id,                      // aynı analiz yanıtı içinde benzersiz
    string SourceType,
    string? SourceUrl,
    string Summary,
    DateTimeOffset? ObservedAt);

/// <summary>`Value` 0..100 veya null; null "kanıt yok" demektir, SIFIR DEĞİLDİR.</summary>
public sealed record AnalysisMetricDto(string Criterion, int? Value, IReadOnlyList<string> EvidenceIds, string? Summary);

public sealed record NeedSignalDto(string Summary, IReadOnlyList<string> EvidenceIds);

public sealed record LeadAnalysisDto(
    string Summary,                 // kısa, güvenli analiz özeti; liste satırındaki analysisSummary'nin kaynağı (v1 §11.1)
    IReadOnlyList<AnalysisMetricDto> Metrics,
    IReadOnlyList<NeedSignalDto> NeedSignals,
    IReadOnlyList<EvidenceDto> Evidence,
    IReadOnlyList<string> Uncertainties,
    IReadOnlyList<string> WhyFit,
    IReadOnlyList<string> WhyNotHigher,
    IReadOnlyList<string> MissingData,
    string Provider,
    string Model,
    string PromptVersion,
    DateTimeOffset AnalysedAt,
    bool IsMock);

public sealed record ScoreBreakdownItemDto(string Criterion, int? RawScore, decimal Weight, decimal? WeightedScore);

/// <summary>Skoru yalnızca backend hesaplar; arayüz yeniden hesaplamaz. Tüm metrikler null ise TotalScore ve Category null'dır.</summary>
public sealed record LeadScoreDto(
    int? TotalScore,
    string? Category,
    int Confidence,
    IReadOnlyList<ScoreBreakdownItemDto> Breakdown,
    string WeightVersion);

public sealed record PrefilterDto(string Decision, string? ReviewReason);

// ---- ResearchJob (v1 §7) ----

/// <summary>POST .../research-jobs gövdesi: en az bir geçerli SourceType.</summary>
public sealed record ResearchStartRequestDto(IReadOnlyList<string> Sources);

/// <summary>`Message` güvenli genel metindir; arayüz yine de ham metni göstermez, `Code`'dan Türkçe metin üretir.</summary>
public sealed record ResearchJobErrorDto(string Code, bool Retryable, DateTimeOffset? RetryAfter, string Message);

public sealed record ResearchJobDto(
    string Id,
    string CampaignId,
    IReadOnlyList<string> Sources,
    string Status,                  // ResearchJobStatus
    int? Progress,                  // 0..100; sağlayıcı ilerleme bildiremezse null
    ResearchJobErrorDto? Error,
    bool IsMock,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt);

// ---- Lead listesi ve detayı (v1 §10, §11) ----

public sealed record LeadScoreSummaryDto(int? TotalScore, string? Category, int Confidence);

public sealed record LeadListItemDto(
    string LeadId,
    CandidateDto Candidate,
    LeadScoreSummaryDto? Score,     // analizi olmayan adayda null (v1 §11.1); asla 0 uydurulmaz
    string? PrimarySignal,
    string? AnalysisSummary,
    string IntentLevel,             // IntentLevel
    string PrefilterDecision,       // PrefilterDecision
    string? ReviewReason);

/// <summary>Kampanya bağlamlı detay. v1 detay yanıtı primarySignal/analysisSummary taşımaz (özet <c>analysis.summary</c>'dir); intent yalnızca liste satırındadır.</summary>
public sealed record LeadDetailDto(
    string CampaignId,
    CandidateDto Candidate,
    PrefilterDto Prefilter,
    LeadAnalysisDto? Analysis,      // analizi olmayan adayda null; candidate ve prefilter yine vardır (v1 §11.1)
    LeadScoreDto? Score);

public sealed record FacetValueDto(string Value, int Count);

public sealed record LeadFacetsDto(
    IReadOnlyList<FacetValueDto> Platforms,
    IReadOnlyList<FacetValueDto> Industries,
    IReadOnlyList<FacetValueDto> Locations);

public sealed record LeadPageDto(
    IReadOnlyList<LeadListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    LeadFacetsDto Facets);

/// <summary>GET .../leads sorgusu (v1 §10). Facet'ler filtrelenmemiş kümeden hesaplanır; puansız adaylar skor filtresiyle eşleşmez.</summary>
public sealed record LeadQuery(
    int? MinScore = null,
    int? MaxScore = null,
    IReadOnlyList<string>? Category = null,
    IReadOnlyList<string>? Platform = null,
    IReadOnlyList<string>? Industry = null,
    IReadOnlyList<string>? Location = null,
    string? Q = null,
    string? PrefilterDecision = null,
    string Sort = "score_desc",
    int Page = 1,
    int PageSize = 20,
    string? DemoState = null);      // yalnız DEMO adaptörü dikkate alır: "error" | "slow"
