using LeadDiscovery.Web.ViewModels.Common;
using LeadDiscovery.Web.ViewModels.Leads;

namespace LeadDiscovery.Web.ViewModels.Adapters;

/// <summary>v1 lead DTO'larını sunum modellerine dönüştürür; skor hesaplamaz.</summary>
public static class LeadMapper
{
    public static LeadRowViewModel ToRow(LeadListItemDto item, int rank, string? selectedId)
    {
        var candidate = item.Candidate;
        return new LeadRowViewModel(
            item.LeadId,
            rank,
            candidate.DisplayName,
            $"{ViewText.SourceType(candidate.SourceType, candidate.IsMock)} · {ViewText.Date(candidate.CollectedAt)}",
            candidate.SourceType,
            item.Score?.TotalScore,
            LeadCategoryExtensions.ParseCategory(item.Score?.Category),
            item.Score?.Confidence ?? 0,
            item.PrimarySignal ?? "—",
            item.AnalysisSummary ?? string.Empty,
            ViewText.Intent(item.IntentLevel),
            item.PrefilterDecision,
            item.PrefilterDecision == "NeedsReview",
            item.ReviewReason,
            candidate.IsMock,
            item.LeadId == selectedId,
            item.Score is not null);
    }

    public static LeadDetailViewModel ToDetail(LeadDetailDto detail)
    {
        var candidate = detail.Candidate;
        var analysis = detail.Analysis;
        var score = detail.Score;

        // v1 §11.1: analizi olmayan adayda analysis ve score birlikte null'dır. Yalnızca biri null ise yanıt tutarsızdır.
        if ((analysis is null) != (score is null))
            throw new InvalidDataException("Lead analysis and score must both be present or both be null.");

        if (analysis is null || score is null)
            return new LeadDetailViewModel
            {
                Id = candidate.Id,
                CampaignId = detail.CampaignId,
                DisplayName = candidate.DisplayName,
                CompanyName = candidate.CompanyName,
                JobTitle = candidate.JobTitle,
                Location = candidate.Location,
                Industry = candidate.Industry,
                CompanySizeBand = candidate.CompanySizeBand,
                SourceType = ViewText.SourceType(candidate.SourceType, candidate.IsMock),
                SourceUrl = ViewText.SafeUrl(candidate.SourceUrl),
                CollectedText = ViewText.Date(candidate.CollectedAt),
                PublicSignals = candidate.PublicSignals,
                Analysed = false,
                PrefilterDecision = detail.Prefilter.Decision,
                ReviewRequired = detail.Prefilter.Decision == "NeedsReview",
                ReviewReason = detail.Prefilter.ReviewReason,
                CandidateIsMock = candidate.IsMock
            };

        var evidenceIds = analysis.Evidence.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        if (evidenceIds.Count != analysis.Evidence.Count
            || analysis.Metrics.SelectMany(item => item.EvidenceIds)
                .Concat(analysis.NeedSignals.SelectMany(item => item.EvidenceIds))
                .Any(id => !evidenceIds.Contains(id)))
        {
            throw new InvalidDataException("Lead analysis evidence references are inconsistent.");
        }

        return new LeadDetailViewModel
        {
            Id = candidate.Id,
            CampaignId = detail.CampaignId,
            DisplayName = candidate.DisplayName,
            CompanyName = candidate.CompanyName,
            JobTitle = candidate.JobTitle,
            Location = candidate.Location,
            Industry = candidate.Industry,
            CompanySizeBand = candidate.CompanySizeBand,
            SourceType = ViewText.SourceType(candidate.SourceType, candidate.IsMock),
            SourceUrl = ViewText.SafeUrl(candidate.SourceUrl),
            CollectedText = ViewText.Date(candidate.CollectedAt),
            PublicSignals = candidate.PublicSignals,
            Analysed = true,
            Summary = analysis.Summary,
            Score = score.TotalScore,
            Category = LeadCategoryExtensions.ParseCategory(score.Category),
            Confidence = score.Confidence,
            ConfidenceLevel = ViewText.ConfidenceLevel(score.Confidence),
            Breakdown = score.Breakdown.Select(item => new BreakdownRowViewModel(
                item.Criterion, ViewText.Criterion(item.Criterion), item.RawScore, item.Weight, item.WeightedScore)).ToList(),
            Metrics = analysis.Metrics.Select(item => new MetricRowViewModel(
                item.Criterion, ViewText.Criterion(item.Criterion), item.Value, item.Summary, item.EvidenceIds)).ToList(),
            WhyFit = analysis.WhyFit,
            WhyNotHigher = analysis.WhyNotHigher,
            MissingData = analysis.MissingData,
            WeightVersion = score.WeightVersion,
            NeedSignals = analysis.NeedSignals.Select(item => new NeedSignalViewModel(item.Summary, item.EvidenceIds)).ToList(),
            Evidence = analysis.Evidence.Select(item => new EvidenceRowViewModel(
                item.Id, ViewText.SourceType(item.SourceType, analysis.IsMock), item.Summary,
                item.ObservedAt is null ? null : ViewText.DateTime(item.ObservedAt.Value), ViewText.SafeUrl(item.SourceUrl))).ToList(),
            Uncertainties = analysis.Uncertainties,
            Provider = analysis.Provider,
            Model = analysis.Model,
            PromptVersion = analysis.PromptVersion,
            AnalysedText = ViewText.DateTime(analysis.AnalysedAt),
            PrefilterDecision = detail.Prefilter.Decision,
            ReviewRequired = detail.Prefilter.Decision == "NeedsReview",
            ReviewReason = detail.Prefilter.ReviewReason,
            CandidateIsMock = candidate.IsMock,
            AnalysisIsMock = analysis.IsMock
        };
    }

    public static IReadOnlyList<FacetOption> ToOptions(
        IEnumerable<FacetValueDto> available,
        IReadOnlyCollection<string> selected,
        Func<string, string>? label = null) =>
        available.Select(item => new FacetOption(
            item.Value, label?.Invoke(item.Value) ?? item.Value, item.Count, selected.Contains(item.Value, StringComparer.Ordinal))).ToList();
}
