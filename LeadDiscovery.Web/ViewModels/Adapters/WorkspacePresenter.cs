using LeadDiscovery.Web.ViewModels.Campaigns;
using LeadDiscovery.Web.ViewModels.Common;
using LeadDiscovery.Web.ViewModels.Icp;

namespace LeadDiscovery.Web.ViewModels.Adapters;

/// <summary>
/// Sayfaların ihtiyaç duyduğu ViewModel'leri <see cref="IWorkspaceDataSource"/> üzerinden hazırlar.
/// Controller'lar bu sınıfı çağırıp sonucu görünüme verir; sunum orkestrasyonu controller'a girmez.
/// Bulunamayan kayıtlar null döner; veri kaynağı hataları <see cref="DataSourceUnavailableException"/> olarak yukarı taşınır.
/// </summary>
public sealed class WorkspacePresenter
{
    private readonly IWorkspaceDataSource _data;

    public WorkspacePresenter(IWorkspaceDataSource data) => _data = data;

    public async Task<CampaignListViewModel> CampaignListAsync(CancellationToken ct = default)
    {
        var campaigns = await _data.GetCampaignsAsync(ct);
        return new CampaignListViewModel
        {
            Campaigns = campaigns.Select(WorkspaceMapper.ToSummary).ToList(),
            IsDemo = _data.IsDemo
        };
    }

    // ---- Ürün ----

    public async Task<ProductFormViewModel?> ProductFormAsync(string campaignId, CancellationToken ct = default)
    {
        var product = await _data.GetProductAsync(campaignId, ct);
        return product is null ? null : ProductFormViewModel.FromDto(campaignId, product);
    }

    /// <summary>Ürün + kampanya oluşturur; yeni kampanyanın kimliğini döner.</summary>
    public async Task<string> CreateCampaignAsync(ProductFormViewModel form, CancellationToken ct = default) =>
        (await _data.CreateCampaignAsync(form.ToDto(), form.UseIcpProposal, ct)).Id;

    public Task UpdateProductAsync(string campaignId, ProductFormViewModel form, CancellationToken ct = default) =>
        _data.UpdateProductAsync(campaignId, form.ToDto(), ct);

    /// <summary>Düzenleme formunun başlığında gösterilecek kampanya adı.</summary>
    public async Task<string?> CampaignNameAsync(string campaignId, CancellationToken ct = default) =>
        (await _data.GetCampaignAsync(campaignId, ct))?.Name;

    // ---- ICP ----

    /// <param name="edited">Doğrulama hatasıyla geri dönen formun değerleri; verilirse bunlar korunur.</param>
    public async Task<IcpReviewViewModel?> IcpReviewAsync(string campaignId, IcpApprovalInput? edited = null, CancellationToken ct = default)
    {
        var campaign = await _data.GetCampaignAsync(campaignId, ct);
        var proposal = await _data.GetIcpProposalAsync(campaignId, ct);
        if (campaign is null || proposal is null) return null;

        var product = await _data.GetProductAsync(campaignId, ct);
        var approved = await _data.GetApprovedIcpAsync(campaignId, ct);
        return WorkspaceMapper.ToIcpReview(campaign, product, proposal, approved, edited);
    }

    /// <summary>ICP'yi onaylar; yeni onay revizyonunu döner. Kampanya/öneri yoksa null.</summary>
    public async Task<int?> ApproveIcpAsync(string campaignId, IcpApprovalInput input, CancellationToken ct = default)
    {
        var proposal = await _data.GetIcpProposalAsync(campaignId, ct);
        if (proposal is null || proposal.Id != input.ProposalId) return null;

        var approved = await _data.ApproveIcpAsync(campaignId, new ApproveIcpRequestDto(proposal.Id, input.ToCriteria()), ct);
        return approved.Revision;
    }
}
