using LeadDiscovery.Web.ViewModels.Common;

namespace LeadDiscovery.Web.ViewModels.Icp;

/// <summary>ICP formundaki bir kriter: mevcut değerler ile önerilen (başlangıç) değerler.</summary>
public sealed record IcpSectionViewModel(
    IcpSectionDefinition Definition,
    string Value,
    IReadOnlyList<string> Suggested);

public sealed class IcpReviewViewModel
{
    public required CampaignHeaderViewModel Header { get; init; }
    public required string ProposalId { get; init; }
    public required IReadOnlyList<IcpSectionViewModel> Sections { get; init; }

    public string ReasoningSummary { get; init; } = string.Empty;
    public int Version { get; init; }

    /// <summary>Öneri gerçek bir yapay zekâ çıktısı değil, ÖRNEK (mock) ise true.</summary>
    public bool IsMock { get; init; }

    /// <summary>Öneri oluşturulmadı, filtreler manuel girilecek.</summary>
    public bool IsManual { get; init; }

    public IReadOnlyList<string> PlatformSuggestions { get; init; } = Array.Empty<string>();

    /// <summary>Ürün girdisine bakan yerel kurallardan çıkan eksik bilgi notları (yapay zekâ değildir).</summary>
    public IReadOnlyList<string> InputHints { get; init; } = Array.Empty<string>();

    public bool IsApproved { get; init; }
    public string? ApprovedAtText { get; init; }
    public int Revision { get; init; }
    public int AddedCount { get; init; }
    public int RemovedCount { get; init; }
}
