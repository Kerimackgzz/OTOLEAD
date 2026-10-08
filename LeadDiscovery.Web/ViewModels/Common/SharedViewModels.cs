namespace LeadDiscovery.Web.ViewModels.Common;

public sealed class ErrorViewModel
{
    public string? RequestId { get; init; }
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}

/// <summary>Boş / hata durumu bileşeni (_StateMessage) girdisi.</summary>
public sealed record StateMessageViewModel(
    string Title,
    string Body,
    StateKind Kind = StateKind.Empty,
    string? ActionText = null,
    string? ActionHref = null,
    string? Detail = null,
    int HeadingLevel = 2);

public enum StateKind
{
    Empty,
    Error,
    Info
}

/// <summary>Kampanya adımları. Yalnızca <see cref="ProductIcp"/> ve <see cref="Results"/> bu sprintte kullanılabilir.</summary>
public enum CampaignStep
{
    ProductIcp = 1,
    Sources = 2,
    Research = 3,
    Prefilter = 4,
    Results = 5
}

/// <summary>Kampanya sayfalarının ortak üst bilgisi ve adım çubuğu (_CampaignHeader) girdisi.</summary>
public sealed record CampaignHeaderViewModel(
    string Id,
    string Name,
    string ProductName,
    string StatusKey,
    string StatusLabel,
    string SalesModelLabel,
    bool IsMock,
    CampaignStep Current);
