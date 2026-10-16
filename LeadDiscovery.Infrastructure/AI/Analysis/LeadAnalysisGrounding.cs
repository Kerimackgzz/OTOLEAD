using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Infrastructure.AI.Analysis;

/// <summary>
/// Kanıtın ADAY GİRDİSİNE dayandığını denetler: model yeni kaynak türü veya bağlantı icat edemez. Şema ve
/// <see cref="LeadAnalysisValidator"/> bunu ifade edemez, çünkü aday yalnızca isteğin içindedir.
/// </summary>
public static class LeadAnalysisGrounding
{
    public static IReadOnlyList<SchemaViolation> Validate(SourceCandidate candidate, LeadAnalysisOutput analysis)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(analysis);

        var allowedUrls = candidate.PublicSignals
            .Select(signal => signal.SourceUrl)
            .Append(candidate.SourceUrl)
            .Where(url => url is not null)
            .ToHashSet(StringComparer.Ordinal);
        var violations = new List<SchemaViolation>();

        for (var i = 0; i < analysis.Evidence.Count; i++)
        {
            var evidence = analysis.Evidence[i];
            if (evidence.SourceType != candidate.SourceType)
                violations.Add(new SchemaViolation($"/evidence/{i}/sourceType", "semantic.evidence-source-type", "Evidence sourceType must equal the candidate's sourceType."));

            if (evidence.SourceUrl is not null && !allowedUrls.Contains(evidence.SourceUrl))
                violations.Add(new SchemaViolation($"/evidence/{i}/sourceUrl", "semantic.evidence-source-url", "Evidence sourceUrl must be copied from the candidate input, or null."));
        }

        return violations;
    }
}
