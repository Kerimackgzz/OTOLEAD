using LeadDiscovery.Web.ViewModels.Campaigns;
using LeadDiscovery.Web.ViewModels.Common;
using LeadDiscovery.Web.ViewModels.Icp;

namespace LeadDiscovery.Web.ViewModels.Adapters;

/// <summary>Sözleşme DTO'larını sunum ViewModel'lerine çevirir. DTO şekli değişince güncellenecek tek yerlerden biridir.</summary>
public static class WorkspaceMapper
{
    public static CampaignSummaryViewModel ToSummary(CampaignSummaryDto c)
    {
        var (key, label) = ViewText.CampaignPill(c.Status, c.IcpStatus, c.LeadCount);
        return new CampaignSummaryViewModel(
            c.Id, c.Name, c.Product.Name, ViewText.SalesModel(c.Product.SalesModel),
            c.Product.Country is null ? null : ViewText.Country(c.Product.Country),
            key, label, ViewText.Date(c.CreatedAt), c.LeadCount, c.ContainsMockData);
    }

    /// <summary>DEMO rozeti yalnızca <c>containsMockData</c>'dan beslenir; kullanıcı girdisi olan ürün/kampanya adına sahte işaret eklenmez.</summary>
    public static CampaignHeaderViewModel ToHeader(CampaignSummaryDto c, CampaignStep current)
    {
        var (key, label) = ViewText.CampaignPill(c.Status, c.IcpStatus, c.LeadCount);
        return new CampaignHeaderViewModel(
            c.Id, c.Name, c.Product.Name, key, label, ViewText.SalesModel(c.Product.SalesModel), c.ContainsMockData, current);
    }

    // ---- ICP ----

    /// <param name="proposal">Güncel öneri (kimlik ve sürüm belirteci buradan gelir).</param>
    /// <param name="baseline">Önerilen değerlerin kaynağı: onaylıysa özgün öneri, değilse güncel öneri.</param>
    /// <param name="edited">Doğrulama/çakışma sonrası geri dönen formun değerleri; verilirse bunlar KORUNUR.</param>
    public static IcpReviewViewModel ToIcpReview(
        CampaignSummaryDto campaign,
        ProductDto? product,
        IcpProposalDto proposal,
        IcpProposalDto baseline,
        ApprovedIcpDto? approved,
        IcpApprovalInput? edited,
        bool proposalChanged)
    {
        var active = approved?.Profile ?? proposal.Profile;

        var sections = IcpSections.All
            .Select(def => new IcpSectionViewModel(
                def,
                edited is not null ? ListText.Join(ListText.Split(edited.ValueOf(def.Key))) : ListText.Join(Values(active, def.Key)),
                Values(baseline.Profile, def.Key)))
            .ToList();

        var selectedPlatforms = edited is not null ? edited.PlatformSuggestions ?? [] : active.PlatformSuggestions;

        return new IcpReviewViewModel
        {
            Header = ToHeader(campaign, CampaignStep.ProductIcp),
            ProposalId = proposal.ProposalId,
            ProposalVersion = proposal.ProposalVersion,
            Sections = sections,
            PlatformOptions = PlatformOptions(selectedPlatforms, baseline.Profile.PlatformSuggestions),
            ReasoningSummary = proposal.ReasoningSummary,
            ProposalRevision = proposal.Revision,
            IsMock = proposal.IsMock || (approved?.IsMock ?? false),
            ProvenanceText = proposal.Provider is null ? null : string.Join(" · ", new[] { proposal.Provider, proposal.Model, proposal.PromptVersion }.Where(p => !string.IsNullOrEmpty(p))),
            IsManual = proposal.Mode == "Manual",
            InputHints = product is null ? Array.Empty<string>() : InputHints(product),
            IsApproved = approved is not null,
            ApprovedAtText = approved is null ? null : ViewText.DateTime(approved.ApprovedAt),
            Revision = approved?.Revision ?? 0,
            AddedCount = approved is null ? 0 : Difference(approved.Profile, baseline.Profile),
            RemovedCount = approved is null ? 0 : Difference(baseline.Profile, approved.Profile),
            ProposalChanged = proposalChanged
        };
    }

    public static IReadOnlyList<string> Values(IcpProfileDto p, string key) => key switch
    {
        nameof(IcpApprovalInput.Segments) => p.Segments,
        nameof(IcpApprovalInput.Countries) => p.Countries,
        nameof(IcpApprovalInput.Industries) => p.Industries,
        nameof(IcpApprovalInput.SubIndustries) => p.SubIndustries,
        nameof(IcpApprovalInput.CompanySizes) => p.CompanySizes,
        nameof(IcpApprovalInput.JobTitles) => p.JobTitles,
        nameof(IcpApprovalInput.Interests) => p.Interests,
        nameof(IcpApprovalInput.PositiveKeywords) => p.PositiveKeywords,
        nameof(IcpApprovalInput.NegativeKeywords) => p.NegativeKeywords,
        nameof(IcpApprovalInput.NeedSignals) => p.NeedSignals,
        nameof(IcpApprovalInput.PlatformSuggestions) => p.PlatformSuggestions,
        _ => Array.Empty<string>()
    };

    /// <summary>Mecra seçenekleri: gerçek kaynak türleri her zaman; <c>Mock</c> yalnızca öneri veya seçimde varsa gösterilir.</summary>
    private static List<IcpPlatformOptionViewModel> PlatformOptions(IEnumerable<string> selected, IEnumerable<string> suggested)
    {
        var selectedSet = selected.ToHashSet(StringComparer.Ordinal);
        var suggestedSet = suggested.ToHashSet(StringComparer.Ordinal);
        return ContractEnums.SourceType
            .Where(t => t != "Mock" || selectedSet.Contains(t) || suggestedSet.Contains(t))
            .Select(t => new IcpPlatformOptionViewModel(t, ViewText.SourceType(t), selectedSet.Contains(t), suggestedSet.Contains(t)))
            .ToList();
    }

    /// <summary>a içinde olup b içinde olmayan değer sayısı (on bir dizinin tamamında, büyük/küçük harfe duyarsız).</summary>
    private static int Difference(IcpProfileDto a, IcpProfileDto b) =>
        All(a).Zip(All(b), (x, y) => x.Count(v => !y.Contains(v, StringComparer.OrdinalIgnoreCase))).Sum();

    private static IEnumerable<IReadOnlyList<string>> All(IcpProfileDto p)
    {
        yield return p.Segments;
        yield return p.Countries;
        yield return p.Industries;
        yield return p.SubIndustries;
        yield return p.CompanySizes;
        yield return p.JobTitles;
        yield return p.Interests;
        yield return p.PositiveKeywords;
        yield return p.NegativeKeywords;
        yield return p.PlatformSuggestions;
        yield return p.NeedSignals;
    }

    /// <summary>
    /// Ürün girdisindeki boşlukları not eder. Bunlar YEREL kurallardır (yapay zekâ çıktısı değildir);
    /// gerçek "eksik bilgi önerisi" AI entegrasyonundan gelecektir.
    /// </summary>
    public static IReadOnlyList<string> InputHints(ProductDto p)
    {
        var hints = new List<string>();
        if (string.IsNullOrWhiteSpace(p.Country)) hints.Add("Hedef ülke girilmedi; ülke kriteri boş kalabilir.");
        if (p.MinPrice is null && p.MaxPrice is null) hints.Add("Fiyat aralığı girilmedi; fiyat uyumu için bilgi eksik kalır.");
        if (string.IsNullOrWhiteSpace(p.SolvedProblem)) hints.Add("Ürünün çözdüğü problem yazılmadı; ihtiyaç sinyalleri daha genel aranır.");
        if (p.TargetIndustries is not { Count: > 0 }) hints.Add("Hedef sektör verilmedi; sektör kriterini ICP üzerinde kendiniz belirleyebilirsiniz.");
        return hints;
    }
}
