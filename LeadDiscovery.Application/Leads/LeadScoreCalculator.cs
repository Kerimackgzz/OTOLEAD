using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Domain.Products;

namespace LeadDiscovery.Application.Leads;

public static class LeadScoreCalculator
{
    private static readonly IReadOnlyDictionary<AnalysisCriterion, decimal> B2bWeights =
        new Dictionary<AnalysisCriterion, decimal>
        {
            [AnalysisCriterion.PurchaseIntent] = 0.20m,
            [AnalysisCriterion.NeedSignal] = 0.15m,
            [AnalysisCriterion.ProductFit] = 0.15m,
            [AnalysisCriterion.CustomerFit] = 0.15m,
            [AnalysisCriterion.DecisionAuthority] = 0.15m,
            [AnalysisCriterion.PriceFit] = 0.05m,
            [AnalysisCriterion.InterestFit] = 0.05m,
            [AnalysisCriterion.Activity] = 0.05m,
            [AnalysisCriterion.PurchaseTiming] = 0.05m
        };

    private static readonly IReadOnlyDictionary<AnalysisCriterion, decimal> B2cWeights =
        new Dictionary<AnalysisCriterion, decimal>
        {
            [AnalysisCriterion.PurchaseIntent] = 0.35m,
            [AnalysisCriterion.ProductFit] = 0.20m,
            [AnalysisCriterion.PriceFit] = 0.20m,
            [AnalysisCriterion.Activity] = 0.15m,
            [AnalysisCriterion.InterestFit] = 0.10m
        };

    public static LeadScoreResponse Calculate(SalesModel salesModel, LeadAnalysisOutput analysis)
    {
        ValidateEvidence(analysis);
        var weights = salesModel == SalesModel.B2B ? B2bWeights : B2cWeights;
        var metrics = analysis.Metrics
            .GroupBy(metric => metric.Criterion)
            .ToDictionary(group => group.Key, group => group.ToArray());
        if (metrics.Any(pair => pair.Value.Length != 1))
            throw Validation("analysis.metrics", "analysis.metrics must contain unique criterion values.");
        if (analysis.Metrics.Any(metric => metric.Value is < 0 or > 100))
            throw Validation("analysis.metrics", "metric.value must be between 0 and 100 or null.");

        var available = weights
            .Where(pair => metrics.TryGetValue(pair.Key, out var values) && values[0].Value is not null)
            .ToArray();
        if (available.Length == 0)
        {
            return new LeadScoreResponse(
                null,
                null,
                0,
                weights.Select(pair => new ScoreBreakdownResponse(
                    pair.Key,
                    metrics.TryGetValue(pair.Key, out var value) ? value[0].Value : null,
                    0,
                    null)).ToArray(),
                salesModel == SalesModel.B2B ? "b2b-v1" : "b2c-v1");
        }

        var coverage = available.Sum(pair => pair.Value);
        var breakdown = weights.Select(pair =>
        {
            var metric = metrics.TryGetValue(pair.Key, out var values) ? values[0] : null;
            if (metric?.Value is null)
                return new ScoreBreakdownResponse(pair.Key, null, 0, null);
            var effectiveWeight = pair.Value / coverage;
            return new ScoreBreakdownResponse(
                pair.Key,
                metric.Value,
                decimal.Round(effectiveWeight, 4, MidpointRounding.AwayFromZero),
                decimal.Round(metric.Value.Value * effectiveWeight, 2, MidpointRounding.AwayFromZero));
        }).ToArray();
        var total = Math.Clamp(
            (int)decimal.Round(breakdown.Sum(item => item.WeightedScore ?? 0), 0, MidpointRounding.AwayFromZero),
            0,
            100);
        var evidenceIds = analysis.Evidence.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        var supportedWeight = weights.Sum(pair =>
            metrics.TryGetValue(pair.Key, out var values)
            && values[0].Value is not null
            && values[0].EvidenceIds.Any(evidenceIds.Contains)
                ? pair.Value
                : 0);
        var confidence = Math.Clamp(
            (int)decimal.Round(100 * supportedWeight, 0, MidpointRounding.AwayFromZero),
            0,
            100);
        return new LeadScoreResponse(
            total,
            Category(total),
            confidence,
            breakdown,
            salesModel == SalesModel.B2B ? "b2b-v1" : "b2c-v1");
    }

    private static LeadCategory Category(int score) => score switch
    {
        >= 81 => LeadCategory.Hot,
        >= 61 => LeadCategory.Warm,
        >= 41 => LeadCategory.Potential,
        >= 21 => LeadCategory.Cold,
        _ => LeadCategory.OutOfScope
    };

    private static void ValidateEvidence(LeadAnalysisOutput analysis)
    {
        var evidenceIds = analysis.Evidence.Select(item => item.Id).ToArray();
        if (evidenceIds.Any(string.IsNullOrWhiteSpace)
            || evidenceIds.Distinct(StringComparer.Ordinal).Count() != evidenceIds.Length)
        {
            throw Validation("analysis.evidence", "evidence IDs must be non-empty and unique within an analysis.");
        }

        var known = evidenceIds.ToHashSet(StringComparer.Ordinal);
        if (analysis.Metrics.SelectMany(metric => metric.EvidenceIds)
                .Concat(analysis.NeedSignals.SelectMany(signal => signal.EvidenceIds))
                .Any(id => !known.Contains(id)))
        {
            throw Validation("analysis.evidence", "Every evidenceId must reference evidence in the same analysis.");
        }
        if (analysis.Metrics.Any(metric => metric.Value is null && metric.EvidenceIds.Count > 0))
            throw Validation("analysis.metrics", "A null metric cannot reference evidence.");
    }

    private static RequestValidationException Validation(string key, string message) =>
        new(new Dictionary<string, string[]>(StringComparer.Ordinal) { [key] = [message] });
}
