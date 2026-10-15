using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Infrastructure.Integrations;

/// <summary>
/// Her kaynak adaptörünün çıktısının uyması gereken değişmezler (API v1 §8.1, §13): kimlik ve ad dolu, bağlantılar yalnızca
/// <c>http/https</c>, zamanlar UTC ve <c>isMock</c> kaynak türüyle tutarlı (yalnızca <see cref="SourceType.Mock"/> mock'tur).
/// </summary>
public static class SourceCandidateRules
{
    public static IReadOnlyList<SchemaViolation> Validate(SourceCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var violations = new List<SchemaViolation>();

        if (string.IsNullOrWhiteSpace(candidate.SourceExternalId))
            violations.Add(new SchemaViolation("/sourceExternalId", "semantic.required", "sourceExternalId must not be blank."));

        if (string.IsNullOrWhiteSpace(candidate.DisplayName))
            violations.Add(new SchemaViolation("/displayName", "semantic.required", "displayName must not be blank."));

        if (candidate.SourceUrl is not null && !HttpUrlRule.IsAllowed(candidate.SourceUrl))
            violations.Add(new SchemaViolation("/sourceUrl", "semantic.source-url", "sourceUrl must be an absolute http or https URL without credentials."));

        if (candidate.CollectedAt == default || candidate.CollectedAt.Offset != TimeSpan.Zero)
            violations.Add(new SchemaViolation("/collectedAt", "semantic.utc", "collectedAt must be a UTC timestamp."));

        if (candidate.IsMock != (candidate.SourceType == SourceType.Mock))
            violations.Add(new SchemaViolation("/isMock", "semantic.mock-provenance", "isMock must be true exactly when sourceType is Mock."));

        for (var i = 0; i < candidate.PublicSignals.Count; i++)
        {
            var signal = candidate.PublicSignals[i];
            if (string.IsNullOrWhiteSpace(signal.Text))
                violations.Add(new SchemaViolation($"/publicSignals/{i}/text", "semantic.required", "Signal text must not be blank."));

            if (signal.SourceUrl is not null && !HttpUrlRule.IsAllowed(signal.SourceUrl))
                violations.Add(new SchemaViolation($"/publicSignals/{i}/sourceUrl", "semantic.source-url", "sourceUrl must be an absolute http or https URL without credentials."));

            if (signal.ObservedAt is { } observedAt && observedAt.Offset != TimeSpan.Zero)
                violations.Add(new SchemaViolation($"/publicSignals/{i}/observedAt", "semantic.utc", "observedAt must be a UTC timestamp."));
        }

        return violations;
    }
}
