using LeadDiscovery.Application.Abstractions.AI.Sources;

namespace LeadDiscovery.Application.Research;

public enum ResearchJobStatus { Queued, Running, Completed, Failed, Blocked, Cancelled }
public enum ResearchJobErrorCode { SourceUnavailable, PermissionDenied, RateLimited, Timeout, TransientProviderFailure, InvalidProviderResponse, Cancelled }

public sealed record ResearchJobStartRequest(IReadOnlyList<SourceType>? Sources = null);
public sealed record ResearchJobErrorResponse(
    ResearchJobErrorCode Code,
    bool Retryable,
    DateTimeOffset? RetryAfter,
    string Message);
public sealed record ResearchJobResponse(
    Guid Id,
    Guid CampaignId,
    IReadOnlyList<SourceType> Sources,
    ResearchJobStatus Status,
    int? Progress,
    ResearchJobErrorResponse? Error,
    bool IsMock,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt);

public interface IResearchJobService
{
    Task<ResearchJobResponse> StartAsync(Guid campaignId, ResearchJobStartRequest request, CancellationToken cancellationToken);
    Task<ResearchJobResponse> GetAsync(Guid campaignId, Guid jobId, CancellationToken cancellationToken);
}
