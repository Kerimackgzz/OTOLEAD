namespace LeadDiscovery.Domain.Research;

/// <summary>
/// Ücretli bir dış çağrının (LLM veya web araması) tek satırlık kaydı. Maliyet çağrı anındaki fiyat ayarlarıyla
/// hesaplanan USD tahminidir; TL karşılığı gösterilirken güncel kurla çevrilir, bu yüzden saklanmaz.
/// </summary>
public sealed class UsageEntry
{
    public Guid Id { get; set; }
    public Guid OwnerUserId { get; set; }
    public Guid? CampaignId { get; set; }
    public Guid? JobId { get; set; }

    /// <summary><c>Llm</c> veya <c>Search</c>.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Prompt kimliği (ör. <c>lead.analyze.batch</c>) veya arama kaynağı (ör. <c>search.LinkedIn</c>).</summary>
    public string Operation { get; set; } = string.Empty;

    public string Provider { get; set; } = string.Empty;
    public string? Model { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public decimal CostUsd { get; set; }
    public bool IsMock { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
