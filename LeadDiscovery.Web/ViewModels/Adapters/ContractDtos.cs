namespace LeadDiscovery.Web.ViewModels.Adapters;

// Bu dosya 08_ILK_API_SOZLESMESI.md (v0 TASLAK) alanlarının FRONTEND'e ait yerel yansımasıdır.
// Sözleşme sahibi Agent 2'dir; buradaki tipler Application DTO'larının yerine geçmez.
// docs/api-contracts/v1.md yayımlanınca yalnızca bu dosya ve WorkspaceMapper güncellenir,
// ViewModel'ler ve Razor görünümleri etkilenmez.
//
// "ÖNERİLEN" ile işaretli alanlar v0 taslağında yoktur; arayüzün ihtiyacı için
// docs/agents/frontend-issue-drafts/ altındaki API değişiklik taleplerinde açıklanmıştır.
// JSON adlandırması camelCase'tir (System.Text.Json web varsayılanları).

public sealed record CampaignDto(
    string Id,
    string Name,                 // ÖNERİLEN: GET /api/campaigns/{id} yanıt şekli taslakta tanımlı değil
    string ProductName,
    string SalesModel,           // B2B | B2C
    string? Country,
    string Status,               // ÖNERİLEN: IcpDraft | IcpApproved | Researching | ResultsReady
    DateTimeOffset CreatedAt,
    int LeadCount,
    bool IsMock);

public sealed record ProductInputDto(
    string? Id,
    string Name,
    string Description,
    string? SolvedProblem,
    string? Country,
    string? Region,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? Currency,
    string SalesModel,
    string? Notes,
    IReadOnlyList<string>? TargetIndustries = null);   // ÖNERİLEN: Aşama 1 "hedeflenen sektörler"

public sealed record IcpProposalDto(
    string Id,                   // ÖNERİLEN: ApprovedICP.proposalId için teklifin kimliği gerekir
    string CampaignId,
    IReadOnlyList<string> Segments,
    IReadOnlyList<string> Countries,
    IReadOnlyList<string> Industries,
    IReadOnlyList<string> SubIndustries,
    IReadOnlyList<string> CompanySizes,
    IReadOnlyList<string> JobTitles,
    IReadOnlyList<string> Interests,
    IReadOnlyList<string> PositiveKeywords,
    IReadOnlyList<string> NegativeKeywords,
    IReadOnlyList<string> PlatformSuggestions,
    string ReasoningSummary,
    int Version,
    bool IsMock);

/// <summary>ICP'nin düzenlenebilir dokuz liste kriteri. Onay isteği ve etkin filtreler için ortak şekil (ÖNERİLEN).</summary>
public sealed record IcpCriteriaDto(
    IReadOnlyList<string> Segments,
    IReadOnlyList<string> Countries,
    IReadOnlyList<string> Industries,
    IReadOnlyList<string> SubIndustries,
    IReadOnlyList<string> CompanySizes,
    IReadOnlyList<string> JobTitles,
    IReadOnlyList<string> Interests,
    IReadOnlyList<string> PositiveKeywords,
    IReadOnlyList<string> NegativeKeywords);

/// <summary>PUT /api/campaigns/{id}/icp/approve istek gövdesi (ÖNERİLEN şekil).</summary>
public sealed record ApproveIcpRequestDto(string ProposalId, IcpCriteriaDto Criteria);

public sealed record IcpEditsDto(IcpCriteriaDto Added, IcpCriteriaDto Removed);

public sealed record ApprovedIcpDto(
    string ProposalId,
    IcpEditsDto UserEdits,
    DateTimeOffset ApprovedAt,
    IcpCriteriaDto ActiveFilters,
    int Revision);

public sealed record CandidateDto(
    string Id,
    string CampaignId,
    string SourceType,
    string? SourceExternalId,
    string? SourceUrl,
    string? SourceContext,       // ÖNERİLEN: örn. topluluk/forum adı
    string DisplayName,
    string? CompanyName,
    string? JobTitle,
    string? Location,
    string? Industry,            // ÖNERİLEN: sektör/konu filtresi için
    IReadOnlyList<string> PublicSignals,
    DateTimeOffset CollectedAt,
    bool IsMock);

public sealed record EvidenceDto(string Summary, string? SourceUrl, DateTimeOffset? ObservedAt);   // ÖNERİLEN alt şekil

// LeadAnalysis.productFit/priceFit/activityFit/authorityFit/interestFit alanlarının tipi taslakta belirsiz;
// arayüz alt puanları LeadScore.breakdown[]'dan okuduğu için bu alanlar bilinçli olarak yansıtılmadı.
public sealed record LeadAnalysisDto(
    string LeadId,
    string IntentLevel,          // High | Medium | Low
    IReadOnlyList<string> NeedSignals,
    IReadOnlyList<EvidenceDto> Evidence,
    IReadOnlyList<string> Uncertainties,
    string AiModel,
    string PromptVersion,
    DateTimeOffset AnalysedAt,
    bool IsMock);

public sealed record ScoreBreakdownItemDto(string Criterion, int Score, int MaxScore);   // ÖNERİLEN alt şekil

public sealed record LeadScoreDto(
    string LeadId,
    int TotalScore,              // 0..100 — backend hesaplar, arayüz yeniden hesaplamaz
    string Category,             // Hot | Warm | Potential | Cold | OutOfScope
    int Confidence,              // 0..100
    IReadOnlyList<ScoreBreakdownItemDto> Breakdown,
    IReadOnlyList<string> WhyFit,
    IReadOnlyList<string> WhyNotHigher,
    IReadOnlyList<string> MissingData,
    string WeightVersion);

public sealed record LeadScoreSummaryDto(int TotalScore, string Category, int Confidence);   // ÖNERİLEN: liste satırı

/// <summary>GET /api/campaigns/{id}/leads öğesi (ÖNERİLEN şekil — taslak liste yanıtını tanımlamıyor).</summary>
public sealed record LeadListItemDto(
    string Id,
    CandidateDto Candidate,
    LeadScoreSummaryDto Score,
    string? PrimarySignal,
    string? AnalysisSummary,
    string? IntentLevel,
    bool ReviewRequired,
    string? ReviewReason);

/// <summary>GET /api/leads/{id} (ÖNERİLEN şekil).</summary>
public sealed record LeadDetailDto(
    string Id,
    CandidateDto Candidate,
    LeadAnalysisDto Analysis,
    LeadScoreDto Score,
    string? PrimarySignal,
    string? AnalysisSummary,
    bool ReviewRequired,
    string? ReviewReason);

public sealed record LeadFacetsDto(
    IReadOnlyList<string> Platforms,
    IReadOnlyList<string> Industries,
    IReadOnlyList<string> Locations);

public sealed record LeadPageDto(
    IReadOnlyList<LeadListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    LeadFacetsDto Facets);

/// <summary>Kampanyaya ait sayfalı lead sorgusu (GET .../leads sorgu dizesinin karşılığı).</summary>
public sealed record LeadQuery(
    int MinScore = 0,
    int MaxScore = 100,
    IReadOnlyList<string>? Categories = null,
    IReadOnlyList<string>? Platforms = null,
    IReadOnlyList<string>? Industries = null,
    IReadOnlyList<string>? Locations = null,
    string? Text = null,
    bool ReviewRequiredOnly = false,
    string Sort = "score_desc",
    int Page = 1,
    int PageSize = 10,
    string? DemoState = null);   // yalnız demo adaptörü dikkate alır: "error" | "slow"
