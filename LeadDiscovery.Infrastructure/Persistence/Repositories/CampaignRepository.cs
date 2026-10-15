using LeadDiscovery.Application.Campaigns;
using LeadDiscovery.Domain.Campaigns;
using Microsoft.EntityFrameworkCore;

namespace LeadDiscovery.Infrastructure.Persistence.Repositories;

public sealed class CampaignRepository(AppDbContext dbContext) : ICampaignRepository
{
    public async Task<(IReadOnlyList<Campaign> Items, long TotalCount)> ListAsync(
        Guid ownerUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Campaigns
            .AsNoTracking()
            .Include(campaign => campaign.Product)
            .Where(campaign => campaign.OwnerUserId == ownerUserId)
            .OrderByDescending(campaign => campaign.UpdatedAt)
            .ThenBy(campaign => campaign.Id);
        var totalCount = await query.LongCountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public Task<Campaign?> GetAsync(Guid ownerUserId, Guid id, CancellationToken cancellationToken) =>
        dbContext.Campaigns
            .Include(campaign => campaign.Product)
            .SingleOrDefaultAsync(
                campaign => campaign.Id == id && campaign.OwnerUserId == ownerUserId,
                cancellationToken);

    public void Add(Campaign campaign) => dbContext.Campaigns.Add(campaign);
    public void Remove(Campaign campaign) => dbContext.Campaigns.Remove(campaign);
}
