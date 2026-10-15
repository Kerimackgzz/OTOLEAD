using LeadDiscovery.Domain.Products;

namespace LeadDiscovery.Domain.Campaigns;

public sealed class Campaign
{
    public Guid Id { get; set; }
    public Guid OwnerUserId { get; set; }
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public CampaignStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Product Product { get; set; } = null!;
}
