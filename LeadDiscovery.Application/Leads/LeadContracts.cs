using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Sources;

namespace LeadDiscovery.Application.Leads;

public enum PrefilterDecision { Included, Excluded, NeedsReview }
public enum LeadCategory { Hot, Warm, Potential, Cold, OutOfScope }
public enum IntentLevel { High, Medium, Low, Unknown }

public sealed record CandidateResponse(
    Guid Id,
    SourceType SourceType,
    string? SourceUrl,
    string DisplayName,
    string? CompanyName,
    string? JobTitle,
    string? Location,
    string? Industry,
    string? CompanySizeBand,
    IReadOnlyList<string> PublicSignals,
    DateTimeOffset CollectedAt,
    bool IsMock);

public sealed record LeadScoreSummary(int? TotalScore, LeadCategory? Category, int Confidence);
public sealed record ScoreBreakdownResponse(
    AnalysisCriterion Criterion,
    int? RawScore,
    decimal Weight,
    decimal? WeightedScore);
public sealed record LeadScoreResponse(
    int? TotalScore,
    LeadCategory? Category,
    int Confidence,
    IReadOnlyList<ScoreBreakdownResponse> Breakdown,
    string WeightVersion);
public sealed record LeadListItemResponse(
    Guid LeadId,
    CandidateResponse Candidate,
    LeadScoreSummary? Score,
    string? PrimarySignal,
    string? AnalysisSummary,
    IntentLevel IntentLevel,
    PrefilterDecision PrefilterDecision,
    string? ReviewReason);
public sealed record FacetValueResponse(string Value, long Count);
public sealed record LeadFacetsResponse(
    IReadOnlyList<FacetValueResponse> Platforms,
    IReadOnlyList<FacetValueResponse> Industries,
    IReadOnlyList<FacetValueResponse> Locations);
public sealed record CampaignLeadPage(
    IReadOnlyList<LeadListItemResponse> Items,
    int Page,
    int PageSize,
    long TotalCount,
    LeadFacetsResponse Facets);
public sealed record LeadAnalysisResponse(
    IReadOnlyList<AnalysisMetric> Metrics,
    IReadOnlyList<AnalysisNeedSignal> NeedSignals,
    IReadOnlyList<AnalysisEvidence> Evidence,
    IReadOnlyList<string> Uncertainties,
    IReadOnlyList<string> WhyFit,
    IReadOnlyList<string> WhyNotHigher,
    IReadOnlyList<string> MissingData,
    string Summary,
    string Provider,
    string Model,
    string PromptVersion,
    DateTimeOffset AnalysedAt,
    bool IsMock);
public sealed record CampaignLeadDetailResponse(
    Guid CampaignId,
    CandidateResponse Candidate,
    PrefilterResponse Prefilter,
    LeadAnalysisResponse? Analysis,
    LeadScoreResponse? Score);
public sealed record PrefilterResponse(PrefilterDecision Decision, string? ReviewReason);

public sealed record CampaignLeadFilter(
    int? MinScore,
    int? MaxScore,
    IReadOnlyList<LeadCategory> Categories,
    IReadOnlyList<SourceType> Platforms,
    IReadOnlyList<string> Industries,
    IReadOnlyList<string> Locations,
    string? Query,
    PrefilterDecision? PrefilterDecision,
    string Sort,
    int Page,
    int PageSize);

public sealed record LeadIngestionRequest(
    Guid CampaignId,
    SourceCandidate Candidate,
    LeadAnalysisResult? Analysis);

public interface ILeadService
{
    Task<CampaignLeadPage> ListAsync(Guid campaignId, CampaignLeadFilter filter, CancellationToken cancellationToken);
    Task<CampaignLeadDetailResponse> GetAsync(Guid campaignId, Guid leadId, CancellationToken cancellationToken);
    Task<CampaignLeadDetailResponse> PersistAsync(LeadIngestionRequest request, CancellationToken cancellationToken);
}
