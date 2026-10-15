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

    public async Task<IReadOnlyDictionary<Guid, CampaignDerivedStats>> GetDerivedStatsAsync(
        Guid ownerUserId,
        IReadOnlyCollection<Guid> campaignIds,
        CancellationToken cancellationToken)
    {
        if (campaignIds.Count == 0)
            return new Dictionary<Guid, CampaignDerivedStats>();

        // The ICP status follows the current (highest revision) proposal.
        var proposals = await dbContext.IcpProposals
            .AsNoTracking()
            .Where(proposal => proposal.OwnerUserId == ownerUserId && campaignIds.Contains(proposal.CampaignId))
            .Select(proposal => new
            {
                proposal.CampaignId,
                proposal.Revision,
                Approved = proposal.Approval != null,
                proposal.IsMock
            })
            .ToListAsync(cancellationToken);
        var leads = await dbContext.CampaignLeads
            .AsNoTracking()
            .Where(item => item.OwnerUserId == ownerUserId && campaignIds.Contains(item.CampaignId))
            .Select(item => new
            {
                item.CampaignId,
                LeadIsMock = item.Lead.IsMock,
                AnalysisIsMock = item.Analysis != null && item.Analysis.IsMock
            })
            .ToListAsync(cancellationToken);
        var jobs = await dbContext.ResearchJobs
            .AsNoTracking()
            .Where(job => job.OwnerUserId == ownerUserId && campaignIds.Contains(job.CampaignId))
            .Select(job => new { job.CampaignId, job.IsMock })
            .ToListAsync(cancellationToken);

        return campaignIds.Distinct().ToDictionary(
            id => id,
            id =>
            {
                var current = proposals
                    .Where(proposal => proposal.CampaignId == id)
                    .OrderByDescending(proposal => proposal.Revision)
                    .FirstOrDefault();
                var campaignLeads = leads.Where(item => item.CampaignId == id).ToArray();
                var containsMock = proposals.Any(proposal => proposal.CampaignId == id && proposal.IsMock)
                    || campaignLeads.Any(item => item.LeadIsMock || item.AnalysisIsMock)
                    || jobs.Any(job => job.CampaignId == id && job.IsMock);
                return new CampaignDerivedStats(
                    current is null
                        ? IcpStatusSummary.None
                        : current.Approved ? IcpStatusSummary.Approved : IcpStatusSummary.Proposed,
                    campaignLeads.Length,
                    containsMock);
            });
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
