using LeadDiscovery.Application.Research;
using LeadDiscovery.Domain.Research;
using Microsoft.EntityFrameworkCore;

namespace LeadDiscovery.Infrastructure.Persistence.Repositories;

public sealed class ResearchJobRepository(AppDbContext dbContext) : IResearchJobRepository
{
    public Task<ResearchJob?> GetAsync(
        Guid ownerUserId,
        Guid campaignId,
        Guid jobId,
        CancellationToken cancellationToken) =>
        dbContext.ResearchJobs.SingleOrDefaultAsync(
            job => job.Id == jobId && job.OwnerUserId == ownerUserId && job.CampaignId == campaignId,
            cancellationToken);

    public void Add(ResearchJob job) => dbContext.ResearchJobs.Add(job);
}
