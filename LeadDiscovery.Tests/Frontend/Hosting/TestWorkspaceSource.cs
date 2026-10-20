using LeadDiscovery.Web.ViewModels.Adapters;

namespace LeadDiscovery.Tests.Frontend.Hosting;

/// <summary>
/// Gerçek bir kaynağı (genellikle DEMO) saran test çifti: işlem adına göre hata enjekte eder, <c>IsDemo</c>'yu geçersiz kılar ve
/// gönderilen yazma isteklerini kaydeder. Hatalar Task İÇİNDE fırlatılır (<c>async</c>), gerçek bir servis çağrısı gibi.
/// </summary>
internal sealed class TestWorkspaceSource : IWorkspaceDataSource
{
    private readonly IWorkspaceDataSource _inner;

    public TestWorkspaceSource(IWorkspaceDataSource inner) => _inner = inner;

    public bool? IsDemoOverride { get; set; }

    /// <summary>İşlem adı (örn. <c>nameof(GetCampaignsAsync)</c>) → fırlatılacak hata.</summary>
    public Dictionary<string, Exception> Faults { get; } = new(StringComparer.Ordinal);

    /// <summary>Aday ayrıntısını sunum öncesi değiştirir (güvenli olmayan bağlantı, tutarsız kanıt vb. senaryolar için).</summary>
    public Func<LeadDetailDto, LeadDetailDto>? LeadDetailTransform { get; set; }

    public ApproveIcpRequestDto? LastApproval { get; private set; }

    public ProductWriteDto? LastProductWrite { get; private set; }

    public int ApproveCalls { get; private set; }

    public bool IsDemo => IsDemoOverride ?? _inner.IsDemo;

    private void Fault(string operation)
    {
        if (Faults.TryGetValue(operation, out var exception)) throw exception;
    }

    public async Task<PageDto<CampaignSummaryDto>> GetCampaignsAsync(int page = 1, int pageSize = 100, CancellationToken ct = default)
    {
        Fault(nameof(GetCampaignsAsync));
        return await _inner.GetCampaignsAsync(page, pageSize, ct);
    }

    public async Task<CampaignSummaryDto> GetCampaignAsync(string campaignId, CancellationToken ct = default)
    {
        Fault(nameof(GetCampaignAsync));
        return await _inner.GetCampaignAsync(campaignId, ct);
    }

    public async Task<ProductDto> GetProductAsync(string productId, CancellationToken ct = default)
    {
        Fault(nameof(GetProductAsync));
        return await _inner.GetProductAsync(productId, ct);
    }

    public async Task<ProductDto> CreateProductAsync(ProductWriteDto product, CancellationToken ct = default)
    {
        LastProductWrite = product;
        Fault(nameof(CreateProductAsync));
        return await _inner.CreateProductAsync(product, ct);
    }

    public async Task<ProductDto> UpdateProductAsync(string productId, ProductWriteDto product, CancellationToken ct = default)
    {
        LastProductWrite = product;
        Fault(nameof(UpdateProductAsync));
        return await _inner.UpdateProductAsync(productId, product, ct);
    }

    public async Task<CampaignSummaryDto> CreateCampaignAsync(CampaignCreateDto request, CancellationToken ct = default)
    {
        Fault(nameof(CreateCampaignAsync));
        return await _inner.CreateCampaignAsync(request, ct);
    }

    public async Task<IcpProposalDto> ProposeIcpAsync(string campaignId, IcpProposeRequestDto request, CancellationToken ct = default)
    {
        Fault(nameof(ProposeIcpAsync));
        return await _inner.ProposeIcpAsync(campaignId, request, ct);
    }

    public async Task<CurrentIcpDto> GetCurrentIcpAsync(string campaignId, CancellationToken ct = default)
    {
        Fault(nameof(GetCurrentIcpAsync));
        return await _inner.GetCurrentIcpAsync(campaignId, ct);
    }

    public async Task<IcpProposalDto> GetIcpProposalAsync(string campaignId, string proposalId, CancellationToken ct = default)
    {
        Fault(nameof(GetIcpProposalAsync));
        return await _inner.GetIcpProposalAsync(campaignId, proposalId, ct);
    }

    public async Task<ApprovedIcpDto> ApproveIcpAsync(string campaignId, ApproveIcpRequestDto request, CancellationToken ct = default)
    {
        ApproveCalls++;
        LastApproval = request;
        Fault(nameof(ApproveIcpAsync));
        return await _inner.ApproveIcpAsync(campaignId, request, ct);
    }

    /// <summary>Araştırma işi durumunu sunum öncesi değiştirir (Blocked/Failed senaryoları için).</summary>
    public Func<ResearchJobDto, ResearchJobDto>? JobTransform { get; set; }

    public ResearchStartRequestDto? LastResearchStart { get; private set; }

    public int StartResearchCalls { get; private set; }

    public async Task<ResearchJobDto> StartResearchAsync(string campaignId, ResearchStartRequestDto request, CancellationToken ct = default)
    {
        StartResearchCalls++;
        LastResearchStart = request;
        Fault(nameof(StartResearchAsync));
        return await _inner.StartResearchAsync(campaignId, request, ct);
    }

    public async Task<ResearchJobDto> GetResearchJobAsync(string campaignId, string jobId, CancellationToken ct = default)
    {
        Fault(nameof(GetResearchJobAsync));
        var job = await _inner.GetResearchJobAsync(campaignId, jobId, ct);
        return JobTransform?.Invoke(job) ?? job;
    }

    public async Task<LeadPageDto> GetLeadsAsync(string campaignId, LeadQuery query, CancellationToken ct = default)
    {
        Fault(nameof(GetLeadsAsync));
        return await _inner.GetLeadsAsync(campaignId, query, ct);
    }

    public async Task<LeadDetailDto> GetLeadAsync(string campaignId, string leadId, CancellationToken ct = default)
    {
        Fault(nameof(GetLeadAsync));
        var detail = await _inner.GetLeadAsync(campaignId, leadId, ct);
        return LeadDetailTransform?.Invoke(detail) ?? detail;
    }
}
