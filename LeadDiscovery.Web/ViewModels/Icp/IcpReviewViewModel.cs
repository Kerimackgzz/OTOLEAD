using LeadDiscovery.Web.ViewModels.Common;

namespace LeadDiscovery.Web.ViewModels.Icp;

/// <summary>ICP formundaki bir kriter: mevcut değerler ile önerilen (başlangıç) değerler.</summary>
public sealed record IcpSectionViewModel(
    IcpSectionDefinition Definition,
    string Value,
    IReadOnlyList<string> Suggested);

/// <summary>Mecra (SourceType) onay kutusu.</summary>
public sealed record IcpPlatformOptionViewModel(string Value, string Label, bool Selected, bool Suggested);

public sealed class IcpReviewViewModel
{
    public required CampaignHeaderViewModel Header { get; init; }

    /// <summary>Formun gizli alanları: opak kimlik ve sürüm belirteci. Arayüz bunları değiştirmez.</summary>
    public required string ProposalId { get; init; }

    public required string ProposalVersion { get; init; }

    public required IReadOnlyList<IcpSectionViewModel> Sections { get; init; }

    public IReadOnlyList<IcpPlatformOptionViewModel> PlatformOptions { get; init; } = Array.Empty<IcpPlatformOptionViewModel>();

    public string ReasoningSummary { get; init; } = string.Empty;
    public int ProposalRevision { get; init; }

    /// <summary>Öneri gerçek bir yapay zekâ çıktısı değil, ÖRNEK (mock) ise true. Yalnızca sözleşmedeki <c>isMock</c>'tan beslenir.</summary>
    public bool IsMock { get; init; }

    /// <summary>Önerinin üretildiği sağlayıcı/model/istem sürümü (varsa). Manuel önerilerde yoktur.</summary>
    public string? ProvenanceText { get; init; }

    /// <summary>Öneri oluşturulmadı, filtreler manuel girilecek (<c>mode = Manual</c>).</summary>
    public bool IsManual { get; init; }

    /// <summary>Ürün girdisine bakan yerel kurallardan çıkan eksik bilgi notları (yapay zekâ değildir).</summary>
    public IReadOnlyList<string> InputHints { get; init; } = Array.Empty<string>();

    public bool IsApproved { get; init; }
    public string? ApprovedAtText { get; init; }
    public int Revision { get; init; }
    public int AddedCount { get; init; }
    public int RemovedCount { get; init; }

    /// <summary>
    /// Sunucu öneriyi siz düzenlerken değiştirdi (409 <c>icp-version-conflict</c> ya da gönderimden sonra sürümün değişmesi).
    /// Kullanıcının düzenlemeleri korunur; form güncel öneri sürümüyle yeniden doldurulur ve yeniden onay istenir.
    /// </summary>
    public bool ProposalChanged { get; init; }
}
