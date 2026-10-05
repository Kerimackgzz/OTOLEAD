using LeadDiscovery.Web.ViewModels.Campaigns;
using LeadDiscovery.Web.ViewModels.Common;
using LeadDiscovery.Web.ViewModels.Icp;

namespace LeadDiscovery.Web.ViewModels.Adapters;

/// <summary>Sözleşme DTO'larını sunum ViewModel'lerine çevirir. DTO şekli değişince güncellenecek tek yer burasıdır.</summary>
public static class WorkspaceMapper
{
    public static CampaignSummaryViewModel ToSummary(CampaignDto c) => new(
        c.Id, c.Name, c.ProductName, ViewText.SalesModel(c.SalesModel), c.Country,
        c.Status, ViewText.CampaignStatus(c.Status), ViewText.Date(c.CreatedAt), c.LeadCount, c.IsMock);

    public static CampaignHeaderViewModel ToHeader(CampaignDto c, CampaignStep current) => new(
        c.Id, c.Name, c.ProductName, c.Status, ViewText.CampaignStatus(c.Status), ViewText.SalesModel(c.SalesModel), c.IsMock, current);

    // ---- ICP ----

    public static IcpReviewViewModel ToIcpReview(
        CampaignDto campaign,
        ProductInputDto? product,
        IcpProposalDto proposal,
        ApprovedIcpDto? approved,
        IcpApprovalInput? edited = null)
    {
        var baseline = Criteria(proposal);
        var current = approved?.ActiveFilters ?? baseline;

        var sections = IcpSections.All
            .Select(def => new IcpSectionViewModel(
                def,
                edited is not null ? ListText.Join(ListText.Split(edited.ValueOf(def.Key))) : ListText.Join(Values(current, def.Key)),
                Values(baseline, def.Key)))
            .ToList();

        return new IcpReviewViewModel
        {
            Header = ToHeader(campaign, CampaignStep.ProductIcp),
            ProposalId = proposal.Id,
            Sections = sections,
            ReasoningSummary = proposal.ReasoningSummary,
            Version = proposal.Version,
            IsMock = proposal.IsMock,
            IsManual = proposal.Version == 0 && !proposal.IsMock,
            PlatformSuggestions = proposal.PlatformSuggestions,
            InputHints = product is null ? Array.Empty<string>() : InputHints(product),
            IsApproved = approved is not null,
            ApprovedAtText = approved is null ? null : ViewText.DateTime(approved.ApprovedAt),
            Revision = approved?.Revision ?? 0,
            AddedCount = approved is null ? 0 : Count(approved.UserEdits.Added),
            RemovedCount = approved is null ? 0 : Count(approved.UserEdits.Removed)
        };
    }

    public static IcpCriteriaDto Criteria(IcpProposalDto p) => new(
        p.Segments, p.Countries, p.Industries, p.SubIndustries, p.CompanySizes,
        p.JobTitles, p.Interests, p.PositiveKeywords, p.NegativeKeywords);

    public static IReadOnlyList<string> Values(IcpCriteriaDto c, string key) => key switch
    {
        nameof(IcpApprovalInput.Segments) => c.Segments,
        nameof(IcpApprovalInput.Countries) => c.Countries,
        nameof(IcpApprovalInput.Industries) => c.Industries,
        nameof(IcpApprovalInput.SubIndustries) => c.SubIndustries,
        nameof(IcpApprovalInput.CompanySizes) => c.CompanySizes,
        nameof(IcpApprovalInput.JobTitles) => c.JobTitles,
        nameof(IcpApprovalInput.Interests) => c.Interests,
        nameof(IcpApprovalInput.PositiveKeywords) => c.PositiveKeywords,
        nameof(IcpApprovalInput.NegativeKeywords) => c.NegativeKeywords,
        _ => Array.Empty<string>()
    };

    private static int Count(IcpCriteriaDto c) =>
        c.Segments.Count + c.Countries.Count + c.Industries.Count + c.SubIndustries.Count + c.CompanySizes.Count
        + c.JobTitles.Count + c.Interests.Count + c.PositiveKeywords.Count + c.NegativeKeywords.Count;

    /// <summary>
    /// Ürün girdisindeki boşlukları not eder. Bunlar YEREL kurallardır (yapay zekâ çıktısı değildir);
    /// gerçek "eksik bilgi önerisi" AI entegrasyonundan gelecektir.
    /// </summary>
    public static IReadOnlyList<string> InputHints(ProductInputDto p)
    {
        var hints = new List<string>();
        if (string.IsNullOrWhiteSpace(p.Country)) hints.Add("Hedef ülke girilmedi; ülke kriteri boş kalabilir.");
        if (p.MinPrice is null && p.MaxPrice is null) hints.Add("Fiyat aralığı girilmedi; fiyat uyumu için bilgi eksik kalır.");
        if (string.IsNullOrWhiteSpace(p.SolvedProblem)) hints.Add("Ürünün çözdüğü problem yazılmadı; ihtiyaç sinyalleri daha genel aranır.");
        if (p.TargetIndustries is not { Count: > 0 }) hints.Add("Hedef sektör verilmedi; sektör kriterini ICP üzerinde kendiniz belirleyebilirsiniz.");
        return hints;
    }
}
