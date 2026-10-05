namespace LeadDiscovery.Web.ViewModels.Campaigns;

public sealed record CampaignSummaryViewModel(
    string Id,
    string Name,
    string ProductName,
    string SalesModelLabel,
    string? Country,
    string StatusKey,
    string StatusLabel,
    string CreatedText,
    int LeadCount,
    bool IsMock);

public sealed class CampaignListViewModel
{
    public IReadOnlyList<CampaignSummaryViewModel> Campaigns { get; init; } = Array.Empty<CampaignSummaryViewModel>();

    /// <summary>Veri kaynağı DEMO ise arayüz bunu açıkça belirtir.</summary>
    public bool IsDemo { get; init; }

    public string? ErrorMessage { get; init; }
}
