using LeadDiscovery.Application.Common;

namespace LeadDiscovery.Application.Campaigns;

public interface ICampaignService
{
    Task<PagedResponse<CampaignResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<CampaignResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<CampaignResponse> CreateAsync(CampaignCreateRequest request, CancellationToken cancellationToken);
    Task<CampaignResponse> UpdateAsync(Guid id, CampaignUpdateRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
