using LeadDiscovery.Domain.Campaigns;

namespace LeadDiscovery.Application.Campaigns;

public interface ICampaignRepository
{
    Task<(IReadOnlyList<Campaign> Items, long TotalCount)> ListAsync(
        Guid ownerUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, CampaignDerivedStats>> GetDerivedStatsAsync(
        Guid ownerUserId,
        IReadOnlyCollection<Guid> campaignIds,
        CancellationToken cancellationToken);

    Task<Campaign?> GetAsync(Guid ownerUserId, Guid id, CancellationToken cancellationToken);
    void Add(Campaign campaign);
    void Remove(Campaign campaign);
}
