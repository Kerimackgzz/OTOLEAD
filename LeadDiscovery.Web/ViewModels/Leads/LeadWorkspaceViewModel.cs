using LeadDiscovery.Web.ViewModels.Common;

namespace LeadDiscovery.Web.ViewModels.Leads;

public enum LeadListState { Ready, NoData, NoMatches, Error }

public sealed record FacetOption(string Value, string Label, int Count, bool Selected);

public sealed record LeadRowViewModel(
    string Id,
    int Rank,
    string DisplayName,
    string SubLine,
    string Platform,
    int? Score,
    LeadCategory Category,
    int Confidence,
    string PrimarySignal,
    string Summary,
    string IntentLabel,
    string PrefilterDecision,
    bool ReviewRequired,
    string? ReviewReason,
    bool IsMock,
    bool IsSelected,
    bool Analysed);

public sealed record BreakdownRowViewModel(
    string Criterion,
    string Label,
    int? RawScore,
    decimal Weight,
    decimal? WeightedScore);

public sealed record MetricRowViewModel(
    string Criterion,
    string Label,
    int? Value,
    string? Summary,
    IReadOnlyList<string> EvidenceIds);

public sealed record EvidenceRowViewModel(
    string Id,
    string SourceType,
    string Summary,
    string? ObservedText,
    string? SourceUrl);

public sealed record NeedSignalViewModel(string Summary, IReadOnlyList<string> EvidenceIds);

public sealed class LeadDetailViewModel
{
    public required string Id { get; init; }
    public required string CampaignId { get; init; }
    public required string DisplayName { get; init; }
    public string? CompanyName { get; init; }
    public string? JobTitle { get; init; }
    public string? Location { get; init; }
    public string? Industry { get; init; }
    public string? CompanySizeBand { get; init; }
    public required string SourceType { get; init; }
    public string? SourceUrl { get; init; }
    public string CollectedText { get; init; } = string.Empty;
    public IReadOnlyList<string> PublicSignals { get; init; } = [];
    /// <summary>false: aday henüz analiz edilmedi (v1 §11.1). Skor, metrik ve kanıt alanları boştur; sıfır gösterilmez.</summary>
    public bool Analysed { get; init; }
    public string Summary { get; init; } = string.Empty;
    public int? Score { get; init; }
    public LeadCategory Category { get; init; }
    public int Confidence { get; init; }
    public string ConfidenceLevel { get; init; } = string.Empty;
    public IReadOnlyList<BreakdownRowViewModel> Breakdown { get; init; } = [];
    public IReadOnlyList<MetricRowViewModel> Metrics { get; init; } = [];
    public IReadOnlyList<string> WhyFit { get; init; } = [];
    public IReadOnlyList<string> WhyNotHigher { get; init; } = [];
    public IReadOnlyList<string> MissingData { get; init; } = [];
    public string WeightVersion { get; init; } = string.Empty;
    public IReadOnlyList<NeedSignalViewModel> NeedSignals { get; init; } = [];
    public IReadOnlyList<EvidenceRowViewModel> Evidence { get; init; } = [];
    public IReadOnlyList<string> Uncertainties { get; init; } = [];
    public string Provider { get; init; } = string.Empty;
    public string Model { get; init; } = string.Empty;
    public string PromptVersion { get; init; } = string.Empty;
    public string AnalysedText { get; init; } = string.Empty;
    public required string PrefilterDecision { get; init; }
    public bool ReviewRequired { get; init; }
    public string? ReviewReason { get; init; }
    public bool CandidateIsMock { get; init; }
    public bool AnalysisIsMock { get; init; }
    public bool IsMock => CandidateIsMock || AnalysisIsMock;
}

public sealed class LeadWorkspaceViewModel
{
    public required CampaignHeaderViewModel Header { get; init; }
    public required LeadQueryViewModel Query { get; init; }
    public LeadListState State { get; init; } = LeadListState.Ready;
    public IReadOnlyList<LeadRowViewModel> Rows { get; init; } = [];
    public int TotalCount { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = LeadQueryViewModel.DefaultPageSize;
    public IReadOnlyList<FacetOption> PlatformOptions { get; init; } = [];
    public IReadOnlyList<FacetOption> IndustryOptions { get; init; } = [];
    public IReadOnlyList<FacetOption> LocationOptions { get; init; } = [];
    public LeadDetailViewModel? Selected { get; init; }
    public string? SelectedError { get; init; }
    /// <summary>Onaylı ICP varsa araştırma başlatılabilir (v1 §7); düğme yalnızca o zaman gösterilir.</summary>
    public bool CanStartResearch { get; init; }
    /// <summary>Az önce başlatılan işin durumu (varsa).</summary>
    public ResearchStatusViewModel? Research { get; init; }
    /// <summary>Filtrelenmemiş kampanya kümesindeki aday sayısı (facet toplamı).</summary>
    public int UnfilteredCount { get; init; }
    public string? ErrorMessage { get; init; }
    public string? ErrorReference { get; init; }
    public bool IsDemo { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
    public int RangeStart => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int RangeEnd => Math.Min(TotalCount, Page * PageSize);
}
