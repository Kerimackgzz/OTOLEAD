using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Icp;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Icp;

namespace LeadDiscovery.Application.Research;

/// <summary>A claimed (<c>Running</c>) job handed to the runner. Carries no provider or candidate data.</summary>
public sealed record ResearchJobExecution(
    Guid JobId,
    Guid OwnerUserId,
    Guid CampaignId,
    IReadOnlyList<SourceType> Sources,
    DateTimeOffset StartedAt);

/// <summary>
/// Terminal outcome of one run. <see cref="ErrorCode"/> is null for <c>Completed</c>; the safe message is derived
/// from the code, never from a provider or exception text.
/// </summary>
public sealed record ResearchJobResult(
    ResearchJobStatus Status,
    int? Progress,
    ResearchJobErrorCode? ErrorCode,
    bool Retryable,
    DateTimeOffset? RetryAfter,
    int LeadCount);

/// <summary>
/// Cross-tenant job queue used only by the background worker. Claiming is atomic through optimistic
/// concurrency, so several workers can never run the same job; a <c>Running</c> job whose lease expired
/// (worker crashed) is claimed again.
/// </summary>
public interface IResearchJobDispatcher
{
    Task<ResearchJobExecution?> ClaimNextAsync(DateTimeOffset now, TimeSpan lease, CancellationToken cancellationToken);

    /// <summary>Persists the terminal state. A no-op when the lease was lost to another worker.</summary>
    Task CompleteAsync(
        ResearchJobExecution execution,
        ResearchJobResult result,
        DateTimeOffset now,
        CancellationToken cancellationToken);
}

/// <summary>
/// Runs a claimed job as its owner (the scope's <c>ICurrentUser</c> is the job owner). Known source and
/// contract failures become a typed <see cref="ResearchJobResult"/>; cancellation and unexpected exceptions
/// propagate, and the worker (which logs only the exception type) turns the latter into a safe failure.
/// </summary>
public interface IResearchJobRunner
{
    Task<ResearchJobResult> RunAsync(ResearchJobExecution execution, CancellationToken cancellationToken);
}

public interface ICandidateSourceProvider
{
    /// <summary>Always returns a source; one that is not available throws <see cref="SourceUnavailableException"/> on search.</summary>
    ICandidateSource Resolve(SourceType sourceType);
}

public sealed record LeadAnalysisInput(SourceCandidate Candidate, NormalizedIcpProfile? Profile, ProductBrief Product);

/// <summary>
/// Seam for the lead-analysis step. Returning <c>null</c> stores the candidate without analysis and score
/// (v1 section 11.1). The AI team's analysis port is adapted behind this interface; the analyzer never produces a
/// total score, category or confidence (the backend computes them from the metrics).
/// </summary>
public interface ILeadAnalyzer
{
    Task<LeadAnalysisResult?> AnalyzeAsync(LeadAnalysisInput input, CancellationToken cancellationToken);

    /// <summary>
    /// Analyses several candidates of one run; the result is aligned with <paramref name="inputs"/> (<c>null</c> = store
    /// unanalysed). The default analyses them one by one; an analyzer that can batch (one LLM call for a few candidates)
    /// overrides it.
    /// </summary>
    async Task<IReadOnlyList<LeadAnalysisResult?>> AnalyzeBatchAsync(IReadOnlyList<LeadAnalysisInput> inputs, CancellationToken cancellationToken)
    {
        var results = new List<LeadAnalysisResult?>(inputs.Count);
        foreach (var input in inputs)
            results.Add(await AnalyzeAsync(input, cancellationToken).ConfigureAwait(false));

        return results;
    }
}

/// <summary>Default until a lead-analysis service is connected: candidates are stored unanalysed.</summary>
public sealed class NoAnalysisLeadAnalyzer : ILeadAnalyzer
{
    public Task<LeadAnalysisResult?> AnalyzeAsync(LeadAnalysisInput input, CancellationToken cancellationToken) =>
        Task.FromResult<LeadAnalysisResult?>(null);
}
