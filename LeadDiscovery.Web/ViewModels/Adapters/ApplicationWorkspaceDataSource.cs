using System.Diagnostics;
using System.Text.Json;
using LeadDiscovery.Application.Campaigns;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Application.Icp;
using LeadDiscovery.Application.Leads;
using LeadDiscovery.Application.Products;
using LeadDiscovery.Application.Research;

namespace LeadDiscovery.Web.ViewModels.Adapters;

/// <summary>
/// <see cref="IWorkspaceDataSource"/>'un GERÇEK uygulaması (INTEG-02, ADR-011): Razor sunucu akışı Application servislerini
/// <b>süreç içinde</b> çağırır; kendi <c>/api/v1</c> uçlarına <c>HttpClient</c> isteği YAPMAZ (mimari testle korunur).
///
/// Application yanıtları v1'in tel biçimiyle birebirdir (API denetleyicileri aynı kayıtları döner). Bu yüzden dönüşüm, uygulamanın
/// kendi JSON ayarlarıyla (camelCase, string enum, bilinmeyen alan reddi) yapılır: sözleşme kayarsa sessizce yanlış göstermek yerine
/// <see cref="DataSourceUnavailableException"/> oluşur. Skor ve kategori Backend'den gelir; burada hiçbir değer hesaplanmaz.
///
/// Hata eşlemesi (v1 §12, <c>ApiExceptionHandler</c> ile aynı): doğrulama → 400, bulunamadı (eksik veya başka kiracının) → 404,
/// ICP sürüm çakışması → 409. Servis kullanılamazlığı, eşzamanlı yazma çakışması ve beklenmeyen hatalar
/// <see cref="DataSourceUnavailableException"/> olur; ham istisna iletisi kullanıcıya gösterilmez. 401/403 çerez işleyicisi
/// tarafından sayfa hattında verilir (fallback yetkilendirme politikası); servislerden gelmez.
/// </summary>
public sealed class ApplicationWorkspaceDataSource : IWorkspaceDataSource
{
    private readonly IProductService _products;
    private readonly ICampaignService _campaigns;
    private readonly IIcpService _icp;
    private readonly ILeadService _leads;
    private readonly IResearchJobService _research;
    private readonly JsonSerializerOptions _json;
    private readonly bool _isDemo;

    public ApplicationWorkspaceDataSource(
        IProductService products,
        ICampaignService campaigns,
        IIcpService icp,
        ILeadService leads,
        IResearchJobService research,
        JsonSerializerOptions json,
        bool isDemo)
    {
        _products = products;
        _campaigns = campaigns;
        _icp = icp;
        _leads = leads;
        _research = research;
        _json = json;
        _isDemo = isDemo;
    }

    /// <summary>
    /// Veri gerçek servislerden gelir; ancak AI ve aday kaynakları mock olduğu sürece DEMO işaretleri (bant, "(örnek)") kalır.
    /// Kayıt başına <c>isMock</c> rozetleri her durumda Backend'in verdiği değerden beslenir.
    /// </summary>
    public bool IsDemo => _isDemo;

    public Task<PageDto<CampaignSummaryDto>> GetCampaignsAsync(int page = 1, int pageSize = 100, CancellationToken ct = default) =>
        Call(async () => Convert<PageDto<CampaignSummaryDto>>(await _campaigns.ListAsync(page, pageSize, ct)));

    public Task<CampaignSummaryDto> GetCampaignAsync(string campaignId, CancellationToken ct = default) =>
        Call(async () => Convert<CampaignSummaryDto>(await _campaigns.GetAsync(Id(campaignId), ct)));

    public Task<ProductDto> GetProductAsync(string productId, CancellationToken ct = default) =>
        Call(async () => Convert<ProductDto>(await _products.GetAsync(Id(productId), ct)));

    public Task<ProductDto> CreateProductAsync(ProductWriteDto product, CancellationToken ct = default) =>
        Call(async () => Convert<ProductDto>(await _products.CreateAsync(Convert<ProductWriteRequest>(product), ct)));

    public Task<ProductDto> UpdateProductAsync(string productId, ProductWriteDto product, CancellationToken ct = default) =>
        Call(async () => Convert<ProductDto>(await _products.UpdateAsync(Id(productId), Convert<ProductWriteRequest>(product), ct)));

    public Task<CampaignSummaryDto> CreateCampaignAsync(CampaignCreateDto request, CancellationToken ct = default) =>
        Call(async () => Convert<CampaignSummaryDto>(await _campaigns.CreateAsync(Convert<CampaignCreateRequest>(request), ct)));

    public Task<IcpProposalDto> ProposeIcpAsync(string campaignId, IcpProposeRequestDto request, CancellationToken ct = default) =>
        Call(async () => Convert<IcpProposalDto>(await _icp.ProposeAsync(Id(campaignId), Convert<IcpProposeRequest>(request), ct)));

    public Task<CurrentIcpDto> GetCurrentIcpAsync(string campaignId, CancellationToken ct = default) =>
        Call(async () => Convert<CurrentIcpDto>(await _icp.GetCurrentAsync(Id(campaignId), ct)));

    public Task<IcpProposalDto> GetIcpProposalAsync(string campaignId, string proposalId, CancellationToken ct = default) =>
        Call(async () => Convert<IcpProposalDto>(await _icp.GetProposalAsync(Id(campaignId), Id(proposalId), ct)));

    public Task<ApprovedIcpDto> ApproveIcpAsync(string campaignId, ApproveIcpRequestDto request, CancellationToken ct = default) =>
        Call(async () => Convert<ApprovedIcpDto>(await _icp.ApproveAsync(Id(campaignId), Convert<IcpApproveRequest>(request), ct)));

    public Task<ResearchJobDto> StartResearchAsync(string campaignId, ResearchStartRequestDto request, CancellationToken ct = default) =>
        Call(async () => Convert<ResearchJobDto>(await _research.StartAsync(Id(campaignId), Convert<ResearchJobStartRequest>(request), ct)));

    public Task<ResearchJobDto> GetResearchJobAsync(string campaignId, string jobId, CancellationToken ct = default) =>
        Call(async () => Convert<ResearchJobDto>(await _research.GetAsync(Id(campaignId), Id(jobId), ct)));

    public Task<LeadPageDto> GetLeadsAsync(string campaignId, LeadQuery query, CancellationToken ct = default) =>
        Call(async () => Convert<LeadPageDto>(await _leads.ListAsync(Id(campaignId), ToFilter(query), ct)));

    public Task<LeadDetailDto> GetLeadAsync(string campaignId, string leadId, CancellationToken ct = default) =>
        Call(async () => Convert<LeadDetailDto>(await _leads.GetAsync(Id(campaignId), Id(leadId), ct)));

    /// <summary>Arayüz kimlikleri opak dizgedir; GUID olmayan değer var olamaz, bu yüzden 404 gibi davranır (rota kısıtıyla aynı).</summary>
    private static Guid Id(string value) =>
        Guid.TryParse(value, out var id) ? id : throw new ContractProblemException(ProblemKind.NotFound, traceId: TraceId());

    private static string? TraceId() => Activity.Current?.Id;

    private static CampaignLeadFilter ToFilter(LeadQuery q)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        List<T> Parse<T>(string field, IReadOnlyList<string>? values) where T : struct, Enum
        {
            var result = new List<T>();
            foreach (var value in values ?? [])
            {
                if (Enum.TryParse<T>(value, ignoreCase: false, out var parsed) && Enum.IsDefined(parsed)) result.Add(parsed);
                else errors[field] = [$"Unknown {field} value."];
            }

            return result;
        }

        var categories = Parse<LeadCategory>("category", q.Category);
        var platforms = Parse<Application.Abstractions.AI.Sources.SourceType>("platform", q.Platform);
        PrefilterDecision? decision = null;
        if (q.PrefilterDecision is not null)
        {
            if (Enum.TryParse<PrefilterDecision>(q.PrefilterDecision, ignoreCase: false, out var parsed) && Enum.IsDefined(parsed)) decision = parsed;
            else errors["prefilterDecision"] = ["Unknown prefilterDecision value."];
        }

        if (errors.Count > 0) throw new ContractProblemException(ProblemKind.Validation, errors, TraceId());

        return new CampaignLeadFilter(
            q.MinScore, q.MaxScore, categories, platforms, q.Industry ?? [], q.Location ?? [], q.Q, decision, q.Sort, q.Page, q.PageSize);
    }

    /// <summary>Application kaydını (veya sözleşme DTO'sunu) uygulamanın JSON ayarlarıyla hedef türe dönüştürür.</summary>
    private T Convert<T>(object value)
    {
        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(value, value.GetType(), _json);
            return JsonSerializer.Deserialize<T>(bytes, _json)
                   ?? throw new DataSourceUnavailableException("Servis yanıtı boş.");
        }
        catch (JsonException ex)
        {
            throw new DataSourceUnavailableException("Servis yanıtı v1 sözleşmesine uymuyor.", ex);
        }
    }

    private static async Task<T> Call<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (RequestValidationException ex)
        {
            throw new ContractProblemException(ProblemKind.Validation, ex.Errors, TraceId());
        }
        catch (ResourceNotFoundException)
        {
            throw new ContractProblemException(ProblemKind.NotFound, traceId: TraceId());
        }
        catch (IcpVersionConflictException)
        {
            throw new ContractProblemException(ProblemKind.IcpVersionConflict, traceId: TraceId());
        }
        catch (Exception ex) when (ex is ServiceUnavailableException or PersistenceConflictException)
        {
            // Ham ileti taşınmaz; yalnızca iç istisna günlük için korunur.
            throw new DataSourceUnavailableException("Servis şu anda kullanılamıyor.", ex);
        }
        catch (Exception ex) when (ex is not (ContractProblemException or DataSourceUnavailableException or OperationCanceledException))
        {
            throw new DataSourceUnavailableException("Beklenmeyen servis hatası.", ex);
        }
    }
}
