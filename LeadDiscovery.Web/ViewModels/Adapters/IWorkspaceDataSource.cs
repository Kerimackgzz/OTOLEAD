namespace LeadDiscovery.Web.ViewModels.Adapters;

/// <summary>
/// Arayüzün veri kaynağı (v1 sözleşmesinin süreç içi karşılığı). Şu an tek uygulaması <c>DemoWorkspaceDataSource</c>'dur
/// (bellek içi DEMO veri). Gerçek uygulama, Application servislerini çağıran bir adaptör olacaktır (INTEG-02, ADR-011):
/// Razor sunucu akışı kendi <c>/api/v1</c> uçlarına HTTP isteği YAPMAZ. Bu arayüz o geçiş için sabit kalır.
///
/// Hata sözleşmesi v1 §12'dir ve <see cref="ContractProblemException"/> ile taşınır: 400 doğrulama, 401, 403, 404 (eksik ya da
/// başka kiracının kaydı — ayırt edilemez) ve 409 ICP sürüm çakışması. Kaynağa hiç ulaşılamazsa
/// <see cref="DataSourceUnavailableException"/> fırlatılır.
/// </summary>
public interface IWorkspaceDataSource
{
    /// <summary>Verinin gerçek kaynaktan mı yoksa DEMO kaynağından mı geldiği. DEMO bandı ve etiketleri bunu izler.</summary>
    bool IsDemo { get; }

    Task<PageDto<CampaignSummaryDto>> GetCampaignsAsync(int page = 1, int pageSize = 100, CancellationToken ct = default);

    Task<CampaignSummaryDto> GetCampaignAsync(string campaignId, CancellationToken ct = default);

    Task<ProductDto> GetProductAsync(string productId, CancellationToken ct = default);

    Task<ProductDto> CreateProductAsync(ProductWriteDto product, CancellationToken ct = default);

    /// <summary>PUT: düzenlenebilir kaynağın tamamını değiştirir.</summary>
    Task<ProductDto> UpdateProductAsync(string productId, ProductWriteDto product, CancellationToken ct = default);

    Task<CampaignSummaryDto> CreateCampaignAsync(CampaignCreateDto request, CancellationToken ct = default);

    /// <summary><c>Manual</c> boş ama sürümlü profil üretir; <c>Ai</c> yapılandırılmış sağlayıcıyı veya açık mock sağlayıcıyı çağırır.</summary>
    Task<IcpProposalDto> ProposeIcpAsync(string campaignId, IcpProposeRequestDto request, CancellationToken ct = default);

    /// <summary>Güncel ICP durumu; hiç öneri yoksa 404 (<see cref="ProblemKind.NotFound"/>).</summary>
    Task<CurrentIcpDto> GetCurrentIcpAsync(string campaignId, CancellationToken ct = default);

    /// <summary>Değişmez özgün öneri; önerilen ile onaylanan değerleri karşılaştırmak için.</summary>
    Task<IcpProposalDto> GetIcpProposalAsync(string campaignId, string proposalId, CancellationToken ct = default);

    Task<ApprovedIcpDto> ApproveIcpAsync(string campaignId, ApproveIcpRequestDto request, CancellationToken ct = default);

    /// <summary>Araştırma işini başlatır (v1 §7.1): iş <c>Queued</c> başlar, bir işçi birkaç saniye içinde alır. Kaynaklar boş/geçersizse 400.</summary>
    Task<ResearchJobDto> StartResearchAsync(string campaignId, ResearchStartRequestDto request, CancellationToken ct = default);

    /// <summary>İş durumu (v1 §7.2). Eksik veya başka kiracının iş/kampanyası 404.</summary>
    Task<ResearchJobDto> GetResearchJobAsync(string campaignId, string jobId, CancellationToken ct = default);

    Task<LeadPageDto> GetLeadsAsync(string campaignId, LeadQuery query, CancellationToken ct = default);

    Task<LeadDetailDto> GetLeadAsync(string campaignId, string leadId, CancellationToken ct = default);
}

/// <summary>Veri kaynağına ulaşılamadığında fırlatılır; arayüz bunu "yüklenemedi" durumuna çevirir.</summary>
public sealed class DataSourceUnavailableException : Exception
{
    public DataSourceUnavailableException(string message) : base(message) { }
    public DataSourceUnavailableException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>v1 §12'deki kararlı Problem Details türleri.</summary>
public enum ProblemKind
{
    Unauthorized,
    Forbidden,
    NotFound,
    Validation,
    IcpVersionConflict
}

/// <summary>v1 §12 <c>type</c> değerleri. Kullanıcıya gösterilen metin <c>type</c>'a göre arayüzde üretilir; <c>detail</c> gösterilmez.</summary>
public static class ProblemTypes
{
    public const string Unauthorized = "urn:leaddiscovery:problem:unauthorized";
    public const string Forbidden = "urn:leaddiscovery:problem:forbidden";
    public const string NotFound = "urn:leaddiscovery:problem:not-found";
    public const string Validation = "urn:leaddiscovery:problem:validation";
    public const string IcpVersionConflict = "urn:leaddiscovery:problem:icp-version-conflict";

    public static string For(ProblemKind kind) => kind switch
    {
        ProblemKind.Unauthorized => Unauthorized,
        ProblemKind.Forbidden => Forbidden,
        ProblemKind.NotFound => NotFound,
        ProblemKind.Validation => Validation,
        _ => IcpVersionConflict
    };
}

/// <summary>
/// Sözleşme hatası (RFC 7807). <see cref="Errors"/> yalnızca doğrulamada dolu olur; anahtarlar istek alan yollarıdır
/// (camelCase, örn. <c>proposalVersion</c>, <c>profile.negativeKeywords</c>). <see cref="TraceId"/> kullanıcıya "başvuru kodu" olarak gösterilir.
/// </summary>
public sealed class ContractProblemException : Exception
{
    public ContractProblemException(
        ProblemKind kind,
        IReadOnlyDictionary<string, string[]>? errors = null,
        string? traceId = null)
        : base(ProblemTypes.For(kind))
    {
        Kind = kind;
        Errors = errors ?? new Dictionary<string, string[]>();
        TraceId = traceId;
    }

    public ProblemKind Kind { get; }

    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public string? TraceId { get; }

    public string Type => ProblemTypes.For(Kind);
}
