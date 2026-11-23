using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Icp;

namespace LeadDiscovery.Application.Research;

/// <summary>
/// Adapts the AI team's <see cref="ILeadAnalysisService"/> to the runner's analysis seam. Only an approved ICP is
/// ever analysed against: without one the candidate is stored unanalysed (no placeholder object, v1 section 11.1).
/// The service returns raw metrics and provenance only; the backend computes total score, category and confidence
/// when the result is persisted. A <c>LlmProviderException</c> is deliberately not caught here: the runner maps its
/// internal kind to a typed <c>ResearchJobError</c>.
/// </summary>
public sealed class LeadAnalysisServiceAnalyzer(ILeadAnalysisService analysis) : ILeadAnalyzer
{
    public async Task<LeadAnalysisResult?> AnalyzeAsync(LeadAnalysisInput input, CancellationToken cancellationToken)
    {
        if (input.Profile is null)
            return null;

        return await analysis.AnalyzeAsync(
            new LeadAnalysisRequest
            {
                Product = input.Product,
                ApprovedIcp = ToIcp(input.Profile),
                Candidate = input.Candidate
            },
            cancellationToken);
    }

    public async Task<IReadOnlyList<LeadAnalysisResult?>> AnalyzeBatchAsync(
        IReadOnlyList<LeadAnalysisInput> inputs,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Count == 0)
            return [];

        // Without an approved ICP nothing is analysed (v1 11.1); product and ICP are shared by the whole run.
        if (inputs[0].Profile is null)
            return inputs.Select(_ => (LeadAnalysisResult?)null).ToList();

        var results = await analysis.AnalyzeBatchAsync(
            new LeadAnalysisBatchRequest
            {
                Product = inputs[0].Product,
                ApprovedIcp = ToIcp(inputs[0].Profile!),
                Candidates = inputs.Select(input => input.Candidate).ToList()
            },
            cancellationToken);
        return results.Select(result => (LeadAnalysisResult?)result).ToList();
    }

    private static LeadAnalysisIcp ToIcp(NormalizedIcpProfile profile) => new()
    {
        Segments = profile.Segments ?? [],
        Countries = profile.Countries ?? [],
        Industries = profile.Industries ?? [],
        SubIndustries = profile.SubIndustries ?? [],
        CompanySizes = profile.CompanySizes ?? [],
        JobTitles = profile.JobTitles ?? [],
        Interests = profile.Interests ?? [],
        PositiveKeywords = profile.PositiveKeywords ?? [],
        NegativeKeywords = profile.NegativeKeywords ?? [],
        PlatformSuggestions = profile.PlatformSuggestions ?? [],
        NeedSignals = profile.NeedSignals ?? []
    };
}
