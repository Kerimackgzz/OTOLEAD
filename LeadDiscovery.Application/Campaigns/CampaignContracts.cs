using LeadDiscovery.Application.Products;
using LeadDiscovery.Domain.Campaigns;

namespace LeadDiscovery.Application.Campaigns;

public enum IcpStatusSummary
{
    None,
    Proposed,
    Approved
}

public sealed record CampaignDerivedStats(IcpStatusSummary IcpStatus, int LeadCount, bool ContainsMockData)
{
    public static CampaignDerivedStats Empty { get; } = new(IcpStatusSummary.None, 0, false);
}

public sealed record CampaignCreateRequest(Guid ProductId, string? Name, string? Description);

public sealed record CampaignUpdateRequest(string? Name, string? Description, CampaignStatus? Status);

public sealed record CampaignResponse(
    Guid Id,
    string Name,
    string? Description,
    CampaignStatus Status,
    ProductSummary Product,
    IcpStatusSummary IcpStatus,
    int LeadCount,
    bool ContainsMockData,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
