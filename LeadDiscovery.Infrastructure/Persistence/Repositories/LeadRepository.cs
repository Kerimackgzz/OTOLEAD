using LeadDiscovery.Application.Leads;
using LeadDiscovery.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace LeadDiscovery.Infrastructure.Persistence.Repositories;

public sealed class LeadRepository(AppDbContext dbContext) : ILeadRepository
{
    public Task<Lead?> FindBySourceKeyAsync(
        Guid ownerUserId,
        string sourceKey,
        CancellationToken cancellationToken) =>
        dbContext.Leads
            .Include(lead => lead.Signals)
            .SingleOrDefaultAsync(
                lead => lead.OwnerUserId == ownerUserId && lead.SourceKey == sourceKey,
                cancellationToken);

    public Task<CampaignLead?> GetCampaignLeadAsync(
        Guid ownerUserId,
        Guid campaignId,
        Guid leadId,
        CancellationToken cancellationToken) =>
        WithDetails(dbContext.CampaignLeads)
            .SingleOrDefaultAsync(
                item => item.OwnerUserId == ownerUserId
                    && item.CampaignId == campaignId
                    && item.LeadId == leadId,
                cancellationToken);

    public async Task<IReadOnlyList<CampaignLead>> ListCampaignLeadsAsync(
        Guid ownerUserId,
        Guid campaignId,
        CancellationToken cancellationToken) =>
        await WithDetails(dbContext.CampaignLeads.AsNoTracking())
            .Where(item => item.OwnerUserId == ownerUserId && item.CampaignId == campaignId)
            .ToListAsync(cancellationToken);

    public void Add(Lead lead) => dbContext.Leads.Add(lead);
    public void Add(LeadSignal signal) => dbContext.LeadSignals.Add(signal);
    public void Add(CampaignLead campaignLead) => dbContext.CampaignLeads.Add(campaignLead);
    public void Add(LeadAnalysis analysis) => dbContext.LeadAnalyses.Add(analysis);

    private static IQueryable<CampaignLead> WithDetails(IQueryable<CampaignLead> query) => query
        .Include(item => item.Lead)
        .ThenInclude(lead => lead.Signals)
        .Include(item => item.Analysis)
        .AsSplitQuery();
}
