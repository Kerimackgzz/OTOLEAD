using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Icp;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Abstractions.Authentication;
using LeadDiscovery.Application.Campaigns;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Application.Icp;
using LeadDiscovery.Application.Leads;
using LeadDiscovery.Application.Usage;
using LeadDiscovery.Domain.Icp;

namespace LeadDiscovery.Application.Research;

public sealed class ResearchJobRunner(
    ICurrentUser currentUser,
    ICampaignRepository campaignRepository,
    IIcpRepository icpRepository,
    ICandidateSourceProvider sources,
    ILeadAnalyzer analyzer,
    ILeadService leadService,
    TimeProvider timeProvider) : IResearchJobRunner
{
    /// <summary>Upper bounds keep a job finite even if a source never ends its cursor chain.</summary>
    public const int PageSize = 25;

    public const int MaxPagesPerSource = 8;

    public const int MaxLeadsPerJob = 100;

    public async Task<ResearchJobResult> RunAsync(ResearchJobExecution execution, CancellationToken cancellationToken)
    {
        var campaign = await campaignRepository.GetAsync(currentUser.UserId, execution.CampaignId, cancellationToken);
        if (campaign is null)
            return new ResearchJobResult(ResearchJobStatus.Cancelled, 0, ResearchJobErrorCode.Cancelled, false, null, 0);

        // Every paid call made while this job runs (search, analysis) is metered against this user, campaign and job.
        using var usageScope = UsageContext.Begin(new UsageScope(currentUser.UserId, execution.CampaignId, execution.JobId));

        var approval = (await icpRepository.GetCurrentAsync(currentUser.UserId, execution.CampaignId, cancellationToken))?.Approval;
        var profile = approval is null ? null : IcpService.Profile(approval);
        var query = BuildQuery(approval);
        var product = ProductBriefMapper.ToBrief(campaign.Product);

        var leadCount = 0;
        // The same person/page often appears in several queries and sources: store each source key once per job.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        SourceFailure? firstFailure = null;
        var processed = 0;
        foreach (var sourceType in execution.Sources)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                leadCount += await SearchSourceAsync(
                    sourceType,
                    execution.CampaignId,
                    query,
                    approval,
                    profile,
                    product,
                    MaxLeadsPerJob - leadCount,
                    seen,
                    cancellationToken);
            }
            catch (SourceUnavailableException exception)
            {
                firstFailure ??= FromSource(exception);
            }
            catch (LlmProviderException exception)
            {
                firstFailure ??= FromLlm(exception);
            }
            catch (InvalidSourceCursorException)
            {
                firstFailure ??= new SourceFailure(ResearchJobStatus.Failed, ResearchJobErrorCode.InvalidProviderResponse, false, null);
            }
            catch (RequestValidationException)
            {
                // A candidate or analysis that breaks the contract is provider output we cannot use.
                firstFailure ??= new SourceFailure(ResearchJobStatus.Failed, ResearchJobErrorCode.InvalidProviderResponse, false, null);
            }

            processed++;
        }

        var progress = firstFailure is null
            ? 100
            : (int)Math.Floor(100d * processed / Math.Max(1, execution.Sources.Count));
        return firstFailure is null
            ? new ResearchJobResult(ResearchJobStatus.Completed, 100, null, false, null, leadCount)
            : new ResearchJobResult(
                firstFailure.Status,
                Math.Min(progress, 99),
                firstFailure.Code,
                firstFailure.Retryable,
                firstFailure.RetryAfter,
                leadCount);
    }

    private async Task<int> SearchSourceAsync(
        SourceType sourceType,
        Guid campaignId,
        CandidateSearchQuery baseQuery,
        IcpApproval? approval,
        NormalizedIcpProfile? profile,
        ProductBrief product,
        int remaining,
        HashSet<string> seen,
        CancellationToken cancellationToken)
    {
        var source = sources.Resolve(sourceType);
        var stored = 0;
        string? cursor = null;
        for (var page = 0; page < MaxPagesPerSource && stored < remaining; page++)
        {
            var result = await source.SearchAsync(
                new CandidateSearchQuery
                {
                    Keywords = baseQuery.Keywords,
                    NegativeKeywords = baseQuery.NegativeKeywords,
                    Countries = baseQuery.Countries,
                    JobTitles = baseQuery.JobTitles,
                    Industries = baseQuery.Industries,
                    MaxResults = PageSize,
                    Cursor = cursor
                },
                cancellationToken);

            var fresh = result.Candidates.Where(item => seen.Add(item.SourceKey)).Take(remaining - stored).ToList();

            // The prefilter runs again inside PersistAsync; here it only avoids paying for analysis of candidates the
            // approved ICP already excludes. The rest of the page is analysed together (a few candidates per LLM call).
            var toAnalyse = fresh
                .Where(candidate => LeadPrefilter.Evaluate(approval, candidate).Decision != PrefilterDecision.Excluded)
                .ToList();
            var analyses = toAnalyse.Count == 0
                ? []
                : await analyzer.AnalyzeBatchAsync(
                    toAnalyse.Select(candidate => new LeadAnalysisInput(candidate, profile, product)).ToList(),
                    cancellationToken);
            var analysisByCandidate = new Dictionary<SourceCandidate, LeadAnalysisResult?>(ReferenceEqualityComparer.Instance);
            for (var i = 0; i < toAnalyse.Count; i++)
                analysisByCandidate[toAnalyse[i]] = analyses[i];

            foreach (var candidate in fresh)
            {
                analysisByCandidate.TryGetValue(candidate, out var analysis);
                await leadService.PersistAsync(new LeadIngestionRequest(campaignId, candidate, analysis), cancellationToken);
                stored++;
            }

            cursor = result.NextCursor;
            if (cursor is null)
                break;
        }

        return stored;
    }

    private static CandidateSearchQuery BuildQuery(IcpApproval? approval) => approval is null
        ? new CandidateSearchQuery()
        : new CandidateSearchQuery
        {
            Keywords = approval.PositiveKeywords,
            NegativeKeywords = approval.NegativeKeywords,
            Countries = approval.Countries,
            JobTitles = approval.JobTitles,
            Industries = approval.Industries
        };

    // LlmFailureKind -> v1 ResearchJobError. Timeout, rate limit, transient failure, invalid response and
    // authentication follow the agreed table. InvalidRequest and ProviderError have no v1 code of their own and are
    // reported as InvalidProviderResponse; BudgetExceeded as a non-retryable RateLimited. Open contract question
    // (noted in the PR); the internal llm_* codes never leave this method.
    private SourceFailure FromLlm(LlmProviderException exception)
    {
        DateTimeOffset? retryAfter = exception.RetryAfter is { } wait ? timeProvider.GetUtcNow() + wait : null;
        return exception.Kind switch
        {
            LlmFailureKind.Timeout => new(ResearchJobStatus.Failed, ResearchJobErrorCode.Timeout, true, retryAfter),
            LlmFailureKind.RateLimited => new(ResearchJobStatus.Failed, ResearchJobErrorCode.RateLimited, true, retryAfter),
            LlmFailureKind.Transient => new(ResearchJobStatus.Failed, ResearchJobErrorCode.TransientProviderFailure, true, retryAfter),
            LlmFailureKind.Authentication => new(ResearchJobStatus.Blocked, ResearchJobErrorCode.PermissionDenied, false, null),
            LlmFailureKind.BudgetExceeded => new(ResearchJobStatus.Failed, ResearchJobErrorCode.RateLimited, false, null),
            _ => new(ResearchJobStatus.Failed, ResearchJobErrorCode.InvalidProviderResponse, false, null)
        };
    }

    private SourceFailure FromSource(SourceUnavailableException exception)
    {
        DateTimeOffset? retryAfter = exception.RetryAfter is { } wait ? timeProvider.GetUtcNow() + wait : null;
        return exception.Kind switch
        {
            // No credentials/permission is a blocked job, never an empty successful result (v1 section 7.2).
            SourceFailureKind.NotConfigured => new(ResearchJobStatus.Blocked, ResearchJobErrorCode.SourceUnavailable, false, null),
            SourceFailureKind.PermissionDenied => new(ResearchJobStatus.Blocked, ResearchJobErrorCode.PermissionDenied, false, null),
            SourceFailureKind.RateLimited => new(ResearchJobStatus.Failed, ResearchJobErrorCode.RateLimited, true, retryAfter),
            SourceFailureKind.Timeout => new(ResearchJobStatus.Failed, ResearchJobErrorCode.Timeout, true, retryAfter),
            _ => new(ResearchJobStatus.Failed, ResearchJobErrorCode.TransientProviderFailure, true, retryAfter)
        };
    }

    private sealed record SourceFailure(
        ResearchJobStatus Status,
        ResearchJobErrorCode Code,
        bool Retryable,
        DateTimeOffset? RetryAfter);
}
