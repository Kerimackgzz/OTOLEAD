using LeadDiscovery.Domain.Research;

namespace LeadDiscovery.Application.Research;

public interface IResearchJobRepository
{
    Task<ResearchJob?> GetAsync(Guid ownerUserId, Guid campaignId, Guid jobId, CancellationToken cancellationToken);
    void Add(ResearchJob job);
}
