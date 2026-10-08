using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Infrastructure.AI.Analysis;

/// <summary>
/// JSON Schema'nın ifade edemediği analiz kuralları (API v1 §8): kriter bütünlüğü, kanıt kimliklerinin benzersizliği ve
/// referans bütünlüğü, "null = kanıt yok" anlamı, bağlantı şeması ve UTC zaman. <see cref="StructuredLlmClient"/>'a
/// <c>semanticValidator</c> olarak verildiğinde ihlaller onarım denemesine döner; tükenirse doğrulanmamış analiz
/// asla döndürülmez.
/// </summary>
public static class LeadAnalysisValidator
{
    public static IReadOnlyList<SchemaViolation> Validate(LeadAnalysisOutput analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        var violations = new List<SchemaViolation>();

        var evidenceIds = CollectEvidenceIds(analysis, violations);
        ValidateCriteria(analysis, violations);

        for (var i = 0; i < analysis.Metrics.Count; i++)
            ValidateMetric(analysis.Metrics[i], i, evidenceIds, violations);

        for (var i = 0; i < analysis.NeedSignals.Count; i++)
        {
            var needSignal = analysis.NeedSignals[i];
            var path = $"/needSignals/{i}/evidenceIds";
            if (needSignal.EvidenceIds.Count == 0)
                violations.Add(new SchemaViolation(path, "semantic.need-signal-evidence", "A need signal must reference at least one evidence item."));
            ValidateReferences(needSignal.EvidenceIds, path, evidenceIds, violations);
        }

        return violations;
    }

    private static HashSet<string> CollectEvidenceIds(LeadAnalysisOutput analysis, List<SchemaViolation> violations)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < analysis.Evidence.Count; i++)
        {
            var evidence = analysis.Evidence[i];
            if (!ids.Add(evidence.Id))
                violations.Add(new SchemaViolation($"/evidence/{i}/id", "semantic.evidence-id-duplicate", $"Evidence id '{evidence.Id}' is used more than once."));

            if (evidence.SourceUrl is not null && !HttpUrlRule.IsAllowed(evidence.SourceUrl))
                violations.Add(new SchemaViolation($"/evidence/{i}/sourceUrl", "semantic.source-url", "sourceUrl must be an absolute http or https URL without credentials."));

            if (evidence.ObservedAt is { } observedAt && observedAt.Offset != TimeSpan.Zero)
                violations.Add(new SchemaViolation($"/evidence/{i}/observedAt", "semantic.observed-at-utc", "observedAt must be a UTC timestamp."));
        }

        return ids;
    }

    private static void ValidateCriteria(LeadAnalysisOutput analysis, List<SchemaViolation> violations)
    {
        foreach (var criterion in Enum.GetValues<AnalysisCriterion>())
        {
            var count = analysis.Metrics.Count(metric => metric.Criterion == criterion);
            if (count != 1)
                violations.Add(new SchemaViolation("/metrics", "semantic.criteria", $"Criterion '{criterion}' must appear exactly once but appears {count} times."));
        }

        for (var i = 0; i < analysis.Metrics.Count; i++)
        {
            if (!Enum.IsDefined(analysis.Metrics[i].Criterion))
                violations.Add(new SchemaViolation($"/metrics/{i}/criterion", "semantic.criteria", "Unknown criterion."));
        }
    }

    private static void ValidateMetric(AnalysisMetric metric, int index, HashSet<string> evidenceIds, List<SchemaViolation> violations)
    {
        var path = $"/metrics/{index}";

        if (metric.Value is < 0 or > 100)
            violations.Add(new SchemaViolation($"{path}/value", "semantic.value-range", "value must be 0..100 or null."));

        if (metric.Value is null && metric.EvidenceIds.Count > 0)
            violations.Add(new SchemaViolation($"{path}/evidenceIds", "semantic.null-metric-evidence", "A metric without a value means no evidence and must not reference evidence."));

        if (metric.Value is not null && metric.EvidenceIds.Count == 0)
            violations.Add(new SchemaViolation($"{path}/evidenceIds", "semantic.metric-evidence-required", "A metric with a value must reference evidence; return null when there is none."));

        ValidateReferences(metric.EvidenceIds, $"{path}/evidenceIds", evidenceIds, violations);
    }

    private static void ValidateReferences(IReadOnlyList<string> references, string path, HashSet<string> evidenceIds, List<SchemaViolation> violations)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < references.Count; i++)
        {
            if (!evidenceIds.Contains(references[i]))
                violations.Add(new SchemaViolation($"{path}/{i}", "semantic.evidence-dangling", $"Evidence id '{references[i]}' does not exist in this response."));

            if (!seen.Add(references[i]))
                violations.Add(new SchemaViolation($"{path}/{i}", "semantic.evidence-reference-duplicate", $"Evidence id '{references[i]}' is referenced more than once."));
        }
    }
}
