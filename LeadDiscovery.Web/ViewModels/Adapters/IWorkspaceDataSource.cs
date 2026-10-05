namespace LeadDiscovery.Web.ViewModels.Adapters;

/// <summary>
/// Arayüzün veri kaynağı. Şu an tek uygulaması <c>DemoWorkspaceDataSource</c>'dur (bellek içi DEMO veri).
/// INTEG-02'de aynı arayüzü HTTP üzerinden gerçek API'ye bağlayan bir uygulama eklenir;
/// ViewModel ve görünümler değişmez.
/// </summary>
public interface IWorkspaceDataSource
{
    /// <summary>Verinin gerçek API'den mi yoksa DEMO kaynağından mı geldiği. Arayüzde etiket olarak gösterilir.</summary>
    bool IsDemo { get; }

    Task<IReadOnlyList<CampaignDto>> GetCampaignsAsync(CancellationToken ct = default);

    Task<CampaignDto?> GetCampaignAsync(string campaignId, CancellationToken ct = default);

    Task<ProductInputDto?> GetProductAsync(string campaignId, CancellationToken ct = default);

    /// <summary>Ürün + kampanya oluşturur; <paramref name="proposeIcp"/> açıksa ICP önerisi de üretilir.</summary>
    Task<CampaignDto> CreateCampaignAsync(ProductInputDto product, bool proposeIcp, CancellationToken ct = default);

    Task UpdateProductAsync(string campaignId, ProductInputDto product, CancellationToken ct = default);

    Task<IcpProposalDto?> GetIcpProposalAsync(string campaignId, CancellationToken ct = default);

    Task<ApprovedIcpDto?> GetApprovedIcpAsync(string campaignId, CancellationToken ct = default);

    Task<ApprovedIcpDto> ApproveIcpAsync(string campaignId, ApproveIcpRequestDto request, CancellationToken ct = default);

    Task<LeadPageDto> GetLeadsAsync(string campaignId, LeadQuery query, CancellationToken ct = default);

    Task<LeadDetailDto?> GetLeadAsync(string campaignId, string leadId, CancellationToken ct = default);
}

/// <summary>Veri kaynağına ulaşılamadığında fırlatılır; arayüz bunu "hata" durumuna çevirir.</summary>
public sealed class DataSourceUnavailableException : Exception
{
    public DataSourceUnavailableException(string message) : base(message) { }
    public DataSourceUnavailableException(string message, Exception inner) : base(message, inner) { }
}
