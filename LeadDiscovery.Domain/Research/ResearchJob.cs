namespace LeadDiscovery.Domain.Research;

public sealed class ResearchJob
{
    public Guid Id { get; set; }
    public Guid OwnerUserId { get; set; }
    public Guid CampaignId { get; set; }
    public string[] Sources { get; set; } = [];
    public string Status { get; set; } = string.Empty;
    public int? Progress { get; set; }
    public string? ErrorCode { get; set; }
    public bool? ErrorRetryable { get; set; }
    public DateTimeOffset? ErrorRetryAfter { get; set; }
    public string? ErrorMessage { get; set; }
    public bool IsMock { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
}
