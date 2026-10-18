using LeadDiscovery.Web.ViewModels.Campaigns;
using LeadDiscovery.Web.ViewModels.Icp;
using LeadDiscovery.Web.ViewModels.Leads;

namespace LeadDiscovery.Web.ViewModels.Adapters;

/// <summary>Ürün/kampanya kaydetme sonucu: başarıda kampanya kimliği, sunucu doğrulaması reddederse form hataları.</summary>
public sealed record SaveResult(string? CampaignId, IReadOnlyList<FormError> Errors)
{
    public bool Succeeded => Errors.Count == 0;

    public static SaveResult Ok(string campaignId) => new(campaignId, []);

    public static SaveResult Invalid(IReadOnlyList<FormError> errors) => new(null, errors);
}

public enum IcpApprovalOutcome
{
    /// <summary>Onaylandı; <see cref="IcpApprovalResult.Revision"/> yeni revizyondur.</summary>
    Approved,

    /// <summary>400: sunucu doğrulaması reddetti. Düzenlemeler korunur, hatalar alanlara bağlanır.</summary>
    Invalid,

    /// <summary>409 <c>icp-version-conflict</c>: öneri siz düzenlerken değişti. Düzenlemeler korunur, güncel sürümle yeniden onay istenir.</summary>
    Conflict
}

public sealed record IcpApprovalResult(
    IcpApprovalOutcome Outcome,
    int Revision = 0,
    IcpReviewViewModel? Review = null,
    IReadOnlyList<FormError>? Errors = null);

/// <summary>
/// Sayfaların ihtiyaç duyduğu ViewModel'leri <see cref="IWorkspaceDataSource"/> üzerinden hazırlar.
/// Controller'lar bu sınıfı çağırıp sonucu görünüme verir; sunum orkestrasyonu controller'a girmez.
/// <list type="bullet">
/// <item>Bulunamayan kayıtlar (404: eksik veya başka kiracının) <c>null</c> döner.</item>
/// <item>401/403 <see cref="ContractProblemException"/> olarak yukarı taşınır; <see cref="ContractProblemsAttribute"/> bunları giriş/erişim-yok sayfalarına çevirir.</item>
/// <item>400 doğrulama ve 409 ICP çakışması forma özgü olduğu için sonuç olarak döner; kullanıcının düzenlemeleri korunur.</item>
/// <item>Veri kaynağı hataları <see cref="DataSourceUnavailableException"/> olarak yukarı taşınır.</item>
/// </list>
/// </summary>
public sealed class WorkspacePresenter
{
    /// <summary>Kampanya listesi tek sayfada en çok bu kadar kayıt ister (v1 üst sınırı).</summary>
    public const int CampaignListPageSize = 100;

    private static readonly IReadOnlyDictionary<string, string> ProductLabels = new Dictionary<string, string>
    {
        [nameof(ProductFormViewModel.CampaignName)] = "Kampanya adı",
        [nameof(ProductFormViewModel.Name)] = "Ürün adı",
        [nameof(ProductFormViewModel.Description)] = "Açıklama",
        [nameof(ProductFormViewModel.SolvedProblem)] = "Çözdüğü problem",
        [nameof(ProductFormViewModel.Country)] = "Ülke",
        [nameof(ProductFormViewModel.Region)] = "Bölge",
        [nameof(ProductFormViewModel.MinPrice)] = "En düşük fiyat",
        [nameof(ProductFormViewModel.MaxPrice)] = "En yüksek fiyat",
        [nameof(ProductFormViewModel.Currency)] = "Para birimi",
        [nameof(ProductFormViewModel.SalesModel)] = "Satış modeli",
        [nameof(ProductFormViewModel.TargetIndustries)] = "Hedef sektörler",
        [nameof(ProductFormViewModel.Notes)] = "Notlar"
    };

    private static readonly IReadOnlyDictionary<string, string> IcpLabels = IcpSections.All
        .ToDictionary(s => s.Key, s => s.Label, StringComparer.Ordinal)
        .Append(new KeyValuePair<string, string>(IcpSections.PlatformKey, IcpSections.PlatformLabel))
        .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, string> CampaignRenames = new Dictionary<string, string>
    {
        ["name"] = nameof(ProductFormViewModel.CampaignName)
    };

    private readonly IWorkspaceDataSource _data;

    public WorkspacePresenter(IWorkspaceDataSource data) => _data = data;

    public async Task<CampaignListViewModel> CampaignListAsync(CancellationToken ct = default)
    {
        var page = await _data.GetCampaignsAsync(1, CampaignListPageSize, ct);
        return new CampaignListViewModel
        {
            Campaigns = page.Items.Select(WorkspaceMapper.ToSummary).ToList(),
            TotalCount = page.TotalCount,
            IsDemo = _data.IsDemo
        };
    }

    // ---- Ürün ----

    public async Task<ProductFormViewModel?> ProductFormAsync(string campaignId, CancellationToken ct = default)
    {
        var campaign = await OrNull(() => _data.GetCampaignAsync(campaignId, ct));
        if (campaign is null) return null;

        var product = await OrNull(() => _data.GetProductAsync(campaign.Product.Id, ct));
        return product is null ? null : ProductFormViewModel.FromDto(campaignId, product);
    }

    /// <summary>
    /// v1 akışı: ürün oluştur → kampanya oluştur → ICP öner (<c>Ai</c> veya <c>Manual</c>). Her adım sunucu doğrulamasıyla
    /// reddedilebilir; hatalar form alanlarına bağlanır ve kullanıcının girdisi korunur.
    /// </summary>
    public async Task<SaveResult> CreateCampaignAsync(ProductFormViewModel form, CancellationToken ct = default)
    {
        ProductDto product;
        try
        {
            product = await _data.CreateProductAsync(form.ToWriteDto(), ct);
        }
        catch (ContractProblemException problem) when (problem.Kind == ProblemKind.Validation)
        {
            return SaveResult.Invalid(ContractErrors.ToFormErrors(problem, ProductLabels));
        }

        try
        {
            var campaign = await _data.CreateCampaignAsync(new CampaignCreateDto(product.Id, form.EffectiveCampaignName, null), ct);
            await _data.ProposeIcpAsync(campaign.Id, new IcpProposeRequestDto(form.UseIcpProposal ? "Ai" : "Manual", null), ct);
            return SaveResult.Ok(campaign.Id);
        }
        catch (ContractProblemException problem) when (problem.Kind == ProblemKind.Validation)
        {
            return SaveResult.Invalid(ContractErrors.ToFormErrors(problem, ProductLabels, CampaignRenames));
        }
    }

    /// <summary>Ürünü günceller (PUT, tam kaynak). Kampanya yoksa null.</summary>
    public async Task<SaveResult?> UpdateProductAsync(string campaignId, ProductFormViewModel form, CancellationToken ct = default)
    {
        var campaign = await OrNull(() => _data.GetCampaignAsync(campaignId, ct));
        if (campaign is null) return null;

        try
        {
            await _data.UpdateProductAsync(campaign.Product.Id, form.ToWriteDto(), ct);
            return SaveResult.Ok(campaignId);
        }
        catch (ContractProblemException problem) when (problem.Kind == ProblemKind.Validation)
        {
            return SaveResult.Invalid(ContractErrors.ToFormErrors(problem, ProductLabels));
        }
        catch (ContractProblemException problem) when (problem.Kind == ProblemKind.NotFound)
        {
            return null;
        }
    }

    /// <summary>Düzenleme formunun başlığında gösterilecek kampanya adı.</summary>
    public async Task<string?> CampaignNameAsync(string campaignId, CancellationToken ct = default) =>
        (await OrNull(() => _data.GetCampaignAsync(campaignId, ct)))?.Name;

    // ---- ICP ----

    /// <param name="edited">Doğrulama hatasıyla geri dönen formun değerleri; verilirse bunlar KORUNUR.</param>
    /// <param name="markProposalChanged">409 sonrası: öneri değişti uyarısı her durumda gösterilir.</param>
    public async Task<IcpReviewViewModel?> IcpReviewAsync(
        string campaignId, IcpApprovalInput? edited = null, bool markProposalChanged = false, CancellationToken ct = default)
    {
        var campaign = await OrNull(() => _data.GetCampaignAsync(campaignId, ct));
        var current = campaign is null ? null : await OrNull(() => _data.GetCurrentIcpAsync(campaignId, ct));
        if (campaign is null || current is null) return null;

        // Düz GET .../icp (v1 §6.3): özgün öneri her zaman ayrıca okunur — karşılaştırma tabanı ve değişmez alanlar oradadır.
        var original = await OrNull(() => _data.GetIcpProposalAsync(campaignId, current.ProposalId, ct));
        if (original is null) return null;

        var proposal = original with { ProposalVersion = current.ProposalVersion, Revision = current.IsApproved ? original.Revision : current.Revision };
        var approvedIcp = current.IsApproved && current.ProfileVersion is not null && current.ApprovedAt is not null
            ? new ApprovedIcpDto(current.CampaignId, current.ProposalId, current.ProposalVersion, current.ProfileVersion,
                current.Revision, current.Status, current.Profile, current.IsMock, current.ApprovedAt.Value)
            : null;
        var product = await OrNull(() => _data.GetProductAsync(campaign.Product.Id, ct));

        // Gönderilen sürüm güncelle uyuşmuyorsa (başka biri önerinin sürümünü değiştirdi) kullanıcı uyarılır.
        var changed = markProposalChanged
                      || (edited?.ProposalVersion is { } postedVersion && postedVersion != proposal.ProposalVersion)
                      || (edited?.ProposalId is { } postedId && postedId != proposal.ProposalId);

        return WorkspaceMapper.ToIcpReview(campaign, product, proposal, original, approvedIcp, edited, changed);
    }

    /// <summary>
    /// ICP'yi tam normalize profille onaylar. Kampanya/öneri yoksa null. 409 ve 400 durumlarında düzenlemeler korunur
    /// ve yeniden doldurulmuş inceleme modeli döner.
    /// </summary>
    public async Task<IcpApprovalResult?> ApproveIcpAsync(string campaignId, IcpApprovalInput input, CancellationToken ct = default)
    {
        try
        {
            var approved = await _data.ApproveIcpAsync(campaignId, input.ToRequest(), ct);
            return new IcpApprovalResult(IcpApprovalOutcome.Approved, approved.Revision);
        }
        catch (ContractProblemException problem) when (problem.Kind == ProblemKind.NotFound)
        {
            return null;
        }
        catch (ContractProblemException problem) when (problem.Kind == ProblemKind.IcpVersionConflict)
        {
            // v1 §12.5: yanıt güncel sürümü açıklamaz; istemci öneriyi yeniden yükler ve yerel düzenlemeleri korur.
            var review = await IcpReviewAsync(campaignId, input, markProposalChanged: true, ct: ct);
            return review is null ? null : new IcpApprovalResult(IcpApprovalOutcome.Conflict, Review: review);
        }
        catch (ContractProblemException problem) when (problem.Kind == ProblemKind.Validation)
        {
            var review = await IcpReviewAsync(campaignId, input, ct: ct);
            return review is null
                ? null
                : new IcpApprovalResult(IcpApprovalOutcome.Invalid, Review: review, Errors: ContractErrors.ToFormErrors(problem, IcpLabels));
        }
    }

    // ---- Araştırma (v1 §7) ----

    /// <summary>
    /// Onaylı ICP'nin kaynak önerileriyle (boşsa yalnızca <c>Mock</c>; canlı kaynak bağlanana dek tek geçerli kaynak) araştırma işini
    /// başlatır. Kampanya yoksa/başkasınınsa null (404 sayfası). ICP onaylı değilse Backend'e GİDİLMEZ. Kullanıcıya yalnızca sabit
    /// Türkçe metin döner; sunucunun İngilizce metni gösterilmez.
    /// </summary>
    public async Task<ResearchStartResult?> StartResearchAsync(string campaignId, CancellationToken ct = default)
    {
        var campaign = await OrNull(() => _data.GetCampaignAsync(campaignId, ct));
        if (campaign is null) return null;

        var icp = await OrNull(() => _data.GetCurrentIcpAsync(campaignId, ct));
        if (icp is null || !icp.IsApproved)
            return new ResearchStartResult(ResearchStartOutcome.Invalid, Message: ResearchMessages.IcpNotApproved);

        var sources = icp.Profile.PlatformSuggestions
            .Where(source => ContractEnums.SourceType.Contains(source, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (sources.Count == 0) sources.Add("Mock");

        try
        {
            var job = await _data.StartResearchAsync(campaignId, new ResearchStartRequestDto(sources), ct);
            return new ResearchStartResult(ResearchStartOutcome.Started, job.Id, ResearchMessages.Started);
        }
        catch (ContractProblemException problem) when (problem.Kind == ProblemKind.NotFound)
        {
            return null;
        }
        catch (ContractProblemException problem) when (problem.Kind == ProblemKind.Validation)
        {
            return new ResearchStartResult(ResearchStartOutcome.Invalid, Message: ResearchMessages.Invalid, Reference: problem.TraceId);
        }
        catch (ContractProblemException problem) when (problem.Kind == ProblemKind.IcpVersionConflict)
        {
            return new ResearchStartResult(ResearchStartOutcome.Conflict, Message: ResearchMessages.Conflict, Reference: problem.TraceId);
        }
        catch (DataSourceUnavailableException)
        {
            return new ResearchStartResult(ResearchStartOutcome.Unavailable, Message: ResearchMessages.Unavailable);
        }
    }

    /// <summary>404'ü (eksik veya başka kiracının kaydı) null'a çevirir; 401/403 ve diğer hatalar yukarı taşınır.</summary>
    /// <remarks>Çağrı <c>try</c> içinde yapılır: uygulama 404'ü Task döndürmeden senkron fırlatsa da yakalanır.</remarks>
    private static async Task<T?> OrNull<T>(Func<Task<T>> call) where T : class
    {
        try
        {
            return await call();
        }
        catch (ContractProblemException problem) when (problem.Kind == ProblemKind.NotFound)
        {
            return null;
        }
    }
}
