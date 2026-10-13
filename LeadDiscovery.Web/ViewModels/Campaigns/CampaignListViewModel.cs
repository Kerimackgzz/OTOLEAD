namespace LeadDiscovery.Web.ViewModels.Campaigns;

public sealed record CampaignSummaryViewModel(
    string Id,
    string Name,
    string ProductName,
    string SalesModelLabel,
    string? CountryLabel,
    string StatusKey,
    string StatusLabel,
    string CreatedText,
    int LeadCount,
    bool ContainsMockData);

public sealed class CampaignListViewModel
{
    public IReadOnlyList<CampaignSummaryViewModel> Campaigns { get; init; } = Array.Empty<CampaignSummaryViewModel>();

    /// <summary>Sunucudaki toplam kampanya sayısı; listelenenden büyükse sayfa bunu belirtir.</summary>
    public int TotalCount { get; init; }

    /// <summary>Veri kaynağı DEMO ise arayüz bunu açıkça belirtir.</summary>
    public bool IsDemo { get; init; }

    public string? ErrorMessage { get; init; }
}
