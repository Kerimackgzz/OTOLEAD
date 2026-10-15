using LeadDiscovery.Domain.Leads;

namespace LeadDiscovery.Application.Leads;

public interface ILeadRepository
{
    Task<Lead?> FindBySourceKeyAsync(Guid ownerUserId, string sourceKey, CancellationToken cancellationToken);
    Task<CampaignLead?> GetCampaignLeadAsync(Guid ownerUserId, Guid campaignId, Guid leadId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CampaignLead>> ListCampaignLeadsAsync(Guid ownerUserId, Guid campaignId, CancellationToken cancellationToken);
    void Add(Lead lead);
    void Add(LeadSignal signal);
    void Add(CampaignLead campaignLead);
    void Add(LeadAnalysis analysis);
}
