using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Domain.Icp;

namespace LeadDiscovery.Application.Leads;

public static class LeadPrefilter
{
    public static PrefilterResponse Evaluate(IcpApproval? profile, SourceCandidate candidate)
    {
        if (profile is null)
            return new PrefilterResponse(PrefilterDecision.NeedsReview, "An approved ICP is unavailable.");

        var haystack = string.Join(' ', new[]
            {
                candidate.DisplayName,
                candidate.CompanyName,
                candidate.JobTitle,
                candidate.Location,
                candidate.Industry,
                candidate.CompanySizeBand
            }.Where(value => !string.IsNullOrWhiteSpace(value))
            .Concat(candidate.PublicSignals.Select(signal => signal.Text)));
        if (profile.NegativeKeywords.Any(keyword => Contains(haystack, keyword)))
            return new PrefilterResponse(PrefilterDecision.Excluded, "A negative keyword matched the candidate.");

        var checks = new[]
        {
            Match(profile.Industries, candidate.Industry, "industry"),
            Match(profile.CompanySizes, candidate.CompanySizeBand, "company size"),
            Match(profile.JobTitles, candidate.JobTitle, "job title"),
            Match(profile.Countries, candidate.Location, "location")
        }.OfType<PrefilterResponse>().ToArray();
        var excluded = checks.FirstOrDefault(check => check.Decision == PrefilterDecision.Excluded);
        if (excluded is not null)
            return excluded;
        var review = checks.FirstOrDefault(check => check.Decision == PrefilterDecision.NeedsReview);
        return review ?? new PrefilterResponse(PrefilterDecision.Included, null);
    }

    private static PrefilterResponse? Match(string[] expected, string? actual, string label)
    {
        if (expected.Length == 0)
            return null;
        if (string.IsNullOrWhiteSpace(actual))
            return new PrefilterResponse(PrefilterDecision.NeedsReview, $"Candidate {label} data is missing.");
        return expected.Any(value => Contains(actual, value))
            ? null
            : new PrefilterResponse(PrefilterDecision.Excluded, $"Candidate {label} is outside the approved ICP.");
    }

    private static bool Contains(string value, string expected) =>
        value.Contains(expected.Trim(), StringComparison.OrdinalIgnoreCase);
}
