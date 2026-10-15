using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Abstractions.Authentication;
using LeadDiscovery.Application.Abstractions.Persistence;
using LeadDiscovery.Application.Campaigns;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Domain.Research;

namespace LeadDiscovery.Application.Research;

public sealed class ResearchJobService(
    ICurrentUser currentUser,
    ICampaignRepository campaignRepository,
    IResearchJobRepository repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IResearchJobService
{
    public async Task<ResearchJobResponse> StartAsync(
        Guid campaignId,
        ResearchJobStartRequest request,
        CancellationToken cancellationToken)
    {
        await RequireCampaignAsync(campaignId, cancellationToken);
        if (request.Sources is null || request.Sources.Count == 0)
            throw Validation("sources", "sources must contain at least one source.");
        if (request.Sources.Any(source => !Enum.IsDefined(source)))
            throw Validation("sources", "sources contains an invalid source.");

        var sources = request.Sources.Distinct().ToArray();
        var job = new ResearchJob
        {
            Id = Guid.NewGuid(),
            OwnerUserId = currentUser.UserId,
            CampaignId = campaignId,
            Sources = sources.Select(source => source.ToString()).ToArray(),
            Status = ResearchJobStatus.Queued.ToString(),
            Progress = 0,
            // No live source adapter is wired into the backend yet; every job is served by the mock source (v1 §13).
            IsMock = true,
            CreatedAt = timeProvider.GetUtcNow()
        };
        repository.Add(job);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(job);
    }

    public async Task<ResearchJobResponse> GetAsync(
        Guid campaignId,
        Guid jobId,
        CancellationToken cancellationToken)
    {
        await RequireCampaignAsync(campaignId, cancellationToken);
        return Map(await repository.GetAsync(currentUser.UserId, campaignId, jobId, cancellationToken)
            ?? throw new ResourceNotFoundException());
    }

    private async Task RequireCampaignAsync(Guid campaignId, CancellationToken cancellationToken) =>
        _ = await campaignRepository.GetAsync(currentUser.UserId, campaignId, cancellationToken)
            ?? throw new ResourceNotFoundException();

    private static ResearchJobResponse Map(ResearchJob job) => new(
        job.Id,
        job.CampaignId,
        job.Sources.Select(value => Enum.Parse<SourceType>(value)).ToArray(),
        Enum.Parse<ResearchJobStatus>(job.Status),
        job.Progress,
        job.ErrorCode is null ? null : new ResearchJobErrorResponse(
            Enum.Parse<ResearchJobErrorCode>(job.ErrorCode),
            job.ErrorRetryable ?? false,
            job.ErrorRetryAfter,
            job.ErrorMessage ?? "The research job could not be completed."),
        job.IsMock,
        job.CreatedAt,
        job.StartedAt,
        job.FinishedAt);

    private static RequestValidationException Validation(string key, string message) =>
        new(new Dictionary<string, string[]>(StringComparer.Ordinal) { [key] = [message] });
}
