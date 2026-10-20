using System.Globalization;
using System.Text.Json;

namespace LeadDiscovery.Web.ViewModels.Adapters.Demo;

/// <summary>
/// Bellek içi DEMO veri kaynağı (v1 sözleşmesi şekli). Backend/AI bağlı DEĞİLDİR: veriler <c>demo-workspace.v1.json</c> içindeki
/// kurgusal fixture'dan gelir; oluşturulan/onaylanan kayıtlar yalnızca uygulama yeniden başlayana dek yaşar.
/// Skoru burada hesaplamayız: fixture'daki (backend'den geliyormuş gibi) hazır skor kullanılır; testler fixture'ın v1 §9
/// formülüyle tutarlı olduğunu ayrıca doğrular.
/// Sunucu davranışları (404 eksik/yabancı kayıt ayırt edilemez, 400 doğrulama, 409 ICP sürüm çakışması) v1 §12'yi taklit eder.
/// </summary>
public sealed class DemoWorkspaceDataSource : IWorkspaceDataSource
{
    public const string FixturePath = "ViewModels/Adapters/Demo/demo-workspace.v1.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    // Arama sunucu kültüründen bağımsız olsun: "DÖVİZ" her ortamda "döviz" ile eşleşmeli.
    private static readonly CompareInfo TurkishCompare = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
    private static readonly StringComparer TurkishOrder = StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: true);

    private readonly object _gate = new();
    private readonly TimeProvider _time;
    private readonly List<CampaignSummaryDto> _campaigns;
    private readonly Dictionary<string, ProductDto> _products;
    private readonly Dictionary<string, IcpState> _icp;
    private readonly Dictionary<string, List<LeadRecord>> _leads;
    private readonly Dictionary<string, DemoJob> _jobs = new(StringComparer.Ordinal);
    // Fixture belirteçleri (pv_demo0001, iv_demo0001) ve kimlikleri 100'ün altındadır; üretilenler onlarla çakışmaz.
    private int _sequence = 100;

    public DemoWorkspaceDataSource(Stream fixture, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        var data = JsonSerializer.Deserialize<Fixture>(fixture, JsonOptions)
                   ?? throw new InvalidOperationException("Demo fixture okunamadı.");

        _campaigns = data.Campaigns.ToList();
        _products = data.Products.ToDictionary(p => p.Product.Id, p => p.Product);
        _leads = data.Leads.ToDictionary(l => l.CampaignId, l => l.Items.ToList());

        _icp = new Dictionary<string, IcpState>();
        foreach (var proposal in data.IcpProposals)
        {
            var approved = data.ApprovedIcps.FirstOrDefault(a => a.CampaignId == proposal.CampaignId);
            _icp[proposal.CampaignId] = new IcpState(proposal, proposal.ProposalVersion, proposal.Revision, approved);
        }
    }

    public bool IsDemo => true;

    // ---- Kampanya ----

    public Task<PageDto<CampaignSummaryDto>> GetCampaignsAsync(int page = 1, int pageSize = 100, CancellationToken ct = default)
    {
        var validation = new DemoContractValidation();
        if (page < 1) validation.Add("page", "page must be >= 1.");
        if (pageSize is < 1 or > 100) validation.Add("pageSize", "pageSize must be 1..100.");
        validation.ThrowIfInvalid(NewTraceId());

        lock (_gate)
        {
            var ordered = _campaigns.OrderByDescending(c => c.CreatedAt).Select(Summarize).ToList();
            var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Task.FromResult(new PageDto<CampaignSummaryDto>(items, page, pageSize, ordered.Count));
        }
    }

    public Task<CampaignSummaryDto> GetCampaignAsync(string campaignId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult(Summarize(RequireCampaign(campaignId)));
    }

    public Task<CampaignSummaryDto> CreateCampaignAsync(CampaignCreateDto request, CancellationToken ct = default)
    {
        var validation = new DemoContractValidation();
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is < 1 or > 200) validation.Add("name", "name must be 1..200 characters.");
        if (request.Description is { Length: > 2000 }) validation.Add("description", "description must be at most 2000 characters.");
        validation.ThrowIfInvalid(NewTraceId());

        lock (_gate)
        {
            if (!_products.TryGetValue(request.ProductId ?? string.Empty, out var product)) throw NotFound();

            var now = _time.GetUtcNow();
            var stored = new CampaignSummaryDto(
                NextGuid('c'), name, request.Description, "Draft",
                new ProductSummaryDto(product.Id, product.Name, product.SalesModel, product.Country),
                "None", 0, false, now, now);
            _campaigns.Add(stored);
            return Task.FromResult(Summarize(stored));
        }
    }

    // ---- Ürün ----

    public Task<ProductDto> GetProductAsync(string productId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult(_products.TryGetValue(productId ?? string.Empty, out var p) ? p : throw NotFound());
    }

    public Task<ProductDto> CreateProductAsync(ProductWriteDto product, CancellationToken ct = default)
    {
        DemoContractValidation.ForProduct(product).ThrowIfInvalid(NewTraceId());

        lock (_gate)
        {
            var now = _time.GetUtcNow();
            var stored = ToProduct(NextGuid('d'), product, now, now);
            _products[stored.Id] = stored;
            return Task.FromResult(stored);
        }
    }

    public Task<ProductDto> UpdateProductAsync(string productId, ProductWriteDto product, CancellationToken ct = default)
    {
        DemoContractValidation.ForProduct(product).ThrowIfInvalid(NewTraceId());

        lock (_gate)
        {
            if (!_products.TryGetValue(productId ?? string.Empty, out var existing)) throw NotFound();

            var stored = ToProduct(existing.Id, product, existing.CreatedAt, _time.GetUtcNow());
            _products[stored.Id] = stored;
            return Task.FromResult(stored);
        }
    }

    // ---- ICP ----

    public Task<IcpProposalDto> ProposeIcpAsync(string campaignId, IcpProposeRequestDto request, CancellationToken ct = default)
    {
        var validation = new DemoContractValidation();
        if (!ContractEnums.IcpProposalMode.Contains(request.Mode, StringComparer.Ordinal)) validation.Add("mode", "mode must be Manual or Ai.");
        if (request.AdditionalContext is { Length: > 2000 }) validation.Add("additionalContext", "additionalContext must be at most 2000 characters.");
        validation.ThrowIfInvalid(NewTraceId());

        lock (_gate)
        {
            var campaign = RequireCampaign(campaignId);
            var product = _products[campaign.Product.Id];
            var now = _time.GetUtcNow();
            var proposalId = NextGuid('e');
            var version = NextToken("pv");

            var proposal = request.Mode == "Manual"
                ? DemoIcpFactory.Manual(campaign.Id, proposalId, version, now)
                : DemoIcpFactory.Propose(campaign.Id, proposalId, version, product, now);

            // Yeni öneri öncekini geçersiz kılar (v1 §6.4: superseded proposal 409 döner).
            _icp[campaign.Id] = new IcpState(proposal, version, proposal.Revision, null);
            return Task.FromResult(proposal);
        }
    }

    public Task<CurrentIcpDto> GetCurrentIcpAsync(string campaignId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            RequireCampaign(campaignId);
            if (!_icp.TryGetValue(campaignId, out var state)) throw NotFound();
            var proposal = state.Current;
            var approved = state.Approved;
            return Task.FromResult(new CurrentIcpDto(
                campaignId, proposal.ProposalId, proposal.ProposalVersion, approved?.ProfileVersion,
                approved?.Revision ?? proposal.Revision, approved is null ? proposal.Status : "Approved", proposal.Mode,
                approved?.Profile ?? proposal.Profile, proposal.ReasoningSummary, proposal.Provider, proposal.Model,
                proposal.PromptVersion, proposal.IsMock || (approved?.IsMock ?? false), proposal.CreatedAt, approved?.ApprovedAt));
        }
    }

    public Task<IcpProposalDto> GetIcpProposalAsync(string campaignId, string proposalId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            RequireCampaign(campaignId);
            if (!_icp.TryGetValue(campaignId, out var state) || state.Original.ProposalId != proposalId) throw NotFound();
            return Task.FromResult(state.Original);
        }
    }

    public Task<ApprovedIcpDto> ApproveIcpAsync(string campaignId, ApproveIcpRequestDto request, CancellationToken ct = default)
    {
        DemoContractValidation.ForApproval(request).ThrowIfInvalid(NewTraceId());

        lock (_gate)
        {
            RequireCampaign(campaignId);
            if (!_icp.TryGetValue(campaignId, out var state) || state.Original.ProposalId != request.ProposalId) throw NotFound();

            // Eski/yanlış proposalVersion ya da eşzamanlı değişiklik: 409. Yanıt güncel sürümü AÇIKLAMAZ (v1 §12.5).
            if (!string.Equals(state.CurrentVersion, request.ProposalVersion, StringComparison.Ordinal))
                throw new ContractProblemException(ProblemKind.IcpVersionConflict, traceId: NewTraceId());

            var approved = new ApprovedIcpDto(
                campaignId, state.Original.ProposalId, state.CurrentVersion, NextToken("iv"),
                (state.Approved?.Revision ?? state.CurrentRevision) + 1, "Approved", request.Profile,
                state.Original.IsMock, _time.GetUtcNow());

            _icp[campaignId] = state with { Approved = approved };
            return Task.FromResult(approved);
        }
    }

    /// <summary>
    /// YALNIZCA TEST/DEMO: kampanyanın güncel öneri sürümünü, başka bir istemcinin öneriyi değiştirmiş gibi yeniler.
    /// Sonraki onay, eski <c>proposalVersion</c> ile 409 (<c>icp-version-conflict</c>) alır.
    /// </summary>
    public void SimulateProposalChange(string campaignId)
    {
        lock (_gate)
        {
            if (!_icp.TryGetValue(campaignId, out var state)) throw NotFound();
            _icp[campaignId] = state with { CurrentVersion = NextToken("pv"), CurrentRevision = state.CurrentRevision + 1 };
        }
    }

    // ---- Lead ----

    public Task<ResearchJobDto> StartResearchAsync(string campaignId, ResearchStartRequestDto request, CancellationToken ct = default)
    {
        lock (_gate)
        {
            RequireCampaign(campaignId);
            var sources = (request.Sources ?? []).Distinct(StringComparer.Ordinal).ToList();
            var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
            if (sources.Count == 0) errors["sources"] = ["sources must contain at least one source."];
            else if (sources.Any(s => !ContractEnums.SourceType.Contains(s, StringComparer.Ordinal))) errors["sources"] = ["sources contains an invalid source."];
            if (errors.Count > 0) throw new ContractProblemException(ProblemKind.Validation, errors, NewTraceId());

            var id = $"b0b00000-0000-4000-8000-{_sequence++:D12}";
            var job = new ResearchJobDto(id, campaignId, sources, "Queued", 0, null, true, _time.GetUtcNow(), null, null);
            _jobs[id] = new DemoJob(job, 0);
            return Task.FromResult(job);
        }
    }

    /// <summary>
    /// DEMO ilerlemesi: her okuma işi bir adım ilerletir (Queued → Running → Completed). DEMO aday kümesi sabittir; iş yeni aday EKLEMEZ.
    /// </summary>
    public Task<ResearchJobDto> GetResearchJobAsync(string campaignId, string jobId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            RequireCampaign(campaignId);
            if (!_jobs.TryGetValue(jobId ?? string.Empty, out var state) || state.Job.CampaignId != campaignId) throw NotFound();

            var polls = state.Polls + 1;
            var now = _time.GetUtcNow();
            var current = state.Job;
            var next = polls switch
            {
                1 => current with { Status = "Running", Progress = 50, StartedAt = now },
                _ => current with { Status = "Completed", Progress = 100, StartedAt = current.StartedAt ?? now, FinishedAt = now }
            };
            _jobs[jobId!] = new DemoJob(next, polls);
            return Task.FromResult(next);
        }
    }

    public async Task<LeadPageDto> GetLeadsAsync(string campaignId, LeadQuery query, CancellationToken ct = default)
    {
        // Yükleniyor / hata durumlarını sınamak için: ?demoState=slow | error (gerçek API'de yok sayılır).
        if (string.Equals(query.DemoState, "slow", StringComparison.OrdinalIgnoreCase))
            await Task.Delay(TimeSpan.FromMilliseconds(1500), ct);
        if (string.Equals(query.DemoState, "error", StringComparison.OrdinalIgnoreCase))
            throw new DataSourceUnavailableException("DEMO: hata durumu isteğiyle üretilen yapay hata.");

        DemoContractValidation.ForLeadQuery(query).ThrowIfInvalid(NewTraceId());

        List<LeadRecord> all;
        lock (_gate)
        {
            RequireCampaign(campaignId);
            all = _leads.TryGetValue(campaignId, out var list) ? list.ToList() : [];
        }

        // Facet'ler filtrelenmemiş tüm kampanya kümesinden hesaplanır (v1 §10).
        var facets = new LeadFacetsDto(
            Facet(all.Select(l => l.Detail.Candidate.SourceType)),
            Facet(all.Select(l => l.Detail.Candidate.Industry)),
            Facet(all.Select(l => l.Detail.Candidate.Location)));

        var filtered = all.Where(l => Matches(l, query));
        var sorted = query.Sort switch
        {
            "score_asc" => filtered.OrderBy(l => l.Detail.Score?.TotalScore is null).ThenBy(l => l.Detail.Score?.TotalScore).ThenBy(Name, StringComparer.OrdinalIgnoreCase).ThenBy(l => l.LeadId, StringComparer.Ordinal),
            "name_asc" => filtered.OrderBy(Name, StringComparer.OrdinalIgnoreCase).ThenBy(l => l.LeadId, StringComparer.Ordinal),
            "date_desc" => filtered.OrderByDescending(l => l.Detail.Candidate.CollectedAt).ThenBy(Name, StringComparer.OrdinalIgnoreCase).ThenBy(l => l.LeadId, StringComparer.Ordinal),
            _ => filtered.OrderBy(l => l.Detail.Score?.TotalScore is null).ThenByDescending(l => l.Detail.Score?.TotalScore).ThenBy(Name, StringComparer.OrdinalIgnoreCase).ThenBy(l => l.LeadId, StringComparer.Ordinal)
        };

        var ordered = sorted.ToList();
        var items = ordered.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).Select(ToListItem).ToList();
        return new LeadPageDto(items, query.Page, query.PageSize, ordered.Count, facets);
    }

    public Task<LeadDetailDto> GetLeadAsync(string campaignId, string leadId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            RequireCampaign(campaignId);
            var lead = _leads.TryGetValue(campaignId, out var list) ? list.FirstOrDefault(l => l.LeadId == leadId) : null;
            return Task.FromResult(lead?.Detail ?? throw NotFound());
        }
    }

    // ---- Yardımcılar ----

    /// <summary>Eksik kayıt ve başka kiracının kaydı aynı 404'ü alır (v1 §12.3).</summary>
    private static ContractProblemException NotFound() => new(ProblemKind.NotFound, traceId: NewTraceId());

    private CampaignSummaryDto RequireCampaign(string campaignId) =>
        _campaigns.FirstOrDefault(c => c.Id == campaignId) ?? throw NotFound();

    /// <summary>Türetilen alanları (ürün özeti, icpStatus, leadCount, containsMockData) güncel duruma göre yeniden hesaplar.</summary>
    private CampaignSummaryDto Summarize(CampaignSummaryDto stored)
    {
        var product = _products[stored.Product.Id];
        _icp.TryGetValue(stored.Id, out var icp);
        var leads = _leads.TryGetValue(stored.Id, out var list) ? list : [];

        var mock = icp is { Original.IsMock: true }
                   || leads.Any(l => l.Detail.Candidate.IsMock || (l.Detail.Analysis?.IsMock ?? false));

        return stored with
        {
            Product = new ProductSummaryDto(product.Id, product.Name, product.SalesModel, product.Country),
            IcpStatus = icp is null ? "None" : icp.Approved is null ? "Proposed" : "Approved",
            LeadCount = leads.Count,
            ContainsMockData = mock
        };
    }

    private static ProductDto ToProduct(string id, ProductWriteDto p, DateTimeOffset created, DateTimeOffset updated) => new(
        id, p.Name.Trim(), p.Description, p.SolvedProblem, p.Country?.ToUpperInvariant(), p.Region, p.MinPrice, p.MaxPrice, p.Currency?.ToUpperInvariant(),
        p.SalesModel, p.TargetIndustries, p.Notes, created, updated);

    private string NextGuid(char prefix) => $"{prefix}1000000-0000-4000-8000-{_sequence++:D12}";

    private string NextToken(string prefix) => $"{prefix}_demo{_sequence++:D4}";

    private static string NewTraceId() => $"00-{Guid.NewGuid():N}-{Guid.NewGuid().ToString("N")[..16]}-01";

    private static string Name(LeadRecord lead) => lead.Detail.Candidate.DisplayName;

    private static bool Matches(LeadRecord lead, LeadQuery q)
    {
        var score = lead.Detail.Score?.TotalScore;
        // Puansız (tüm metrikler null) ve analizsiz adaylar skor filtresiyle eşleşmez (v1 §10, §11.1).
        if ((q.MinScore is not null || q.MaxScore is not null) && score is null) return false;
        if (q.MinScore is { } min && score < min) return false;
        if (q.MaxScore is { } max && score > max) return false;

        if (q.PrefilterDecision is not null && lead.Detail.Prefilter.Decision != q.PrefilterDecision) return false;
        if (!In(q.Category, lead.Detail.Score?.Category)) return false;
        if (!In(q.Platform, lead.Detail.Candidate.SourceType)) return false;
        if (!In(q.Industry, lead.Detail.Candidate.Industry)) return false;
        if (!In(q.Location, lead.Detail.Candidate.Location)) return false;

        if (!string.IsNullOrWhiteSpace(q.Q))
        {
            // v1: yalnızca görünen ad, şirket ve unvan aranır.
            var text = q.Q.Trim();
            var c = lead.Detail.Candidate;
            if (!new[] { c.DisplayName, c.CompanyName, c.JobTitle }.Any(h => h is not null && TurkishCompare.IndexOf(h, text, CompareOptions.IgnoreCase) >= 0))
                return false;
        }

        return true;
    }

    private static bool In(IReadOnlyList<string>? selected, string? value) =>
        selected is not { Count: > 0 } || (value is not null && selected.Contains(value, StringComparer.Ordinal));

    private static List<FacetValueDto> Facet(IEnumerable<string?> values) =>
        values.Where(v => !string.IsNullOrWhiteSpace(v)).GroupBy(v => v!, StringComparer.Ordinal)
            .OrderBy(g => g.Key, TurkishOrder)
            .Select(g => new FacetValueDto(g.Key, g.Count()))
            .ToList();

    private static LeadListItemDto ToListItem(LeadRecord l) => new(
        l.LeadId, l.Detail.Candidate,
        l.Detail.Score is null ? null : new LeadScoreSummaryDto(l.Detail.Score.TotalScore, l.Detail.Score.Category, l.Detail.Score.Confidence),
        l.Detail.Analysis is null ? null : l.PrimarySignal, l.Detail.Analysis?.Summary, l.IntentLevel, l.Detail.Prefilter.Decision, l.Detail.Prefilter.ReviewReason);

    private sealed record IcpState(IcpProposalDto Original, string CurrentVersion, int CurrentRevision, ApprovedIcpDto? Approved)
    {
        /// <summary>Özgün öneri, güncel sürüm belirteci ve revizyonla.</summary>
        public IcpProposalDto Current => Original with { ProposalVersion = CurrentVersion, Revision = CurrentRevision };
    }

    private sealed record Fixture(
        List<CampaignSummaryDto> Campaigns,
        List<ProductEntry> Products,
        List<IcpProposalDto> IcpProposals,
        List<ApprovedIcpDto> ApprovedIcps,
        List<LeadGroup> Leads);

    private sealed record DemoJob(ResearchJobDto Job, int Polls);

    private sealed record ProductEntry(string CampaignId, ProductDto Product);

    private sealed record LeadGroup(string CampaignId, List<LeadRecord> Items);

    /// <summary>Liste satırına özgü alanlar (primarySignal, intentLevel) detay DTO'sunda yoktur (v1 §10–11); analysisSummary detaydaki <c>analysis.summary</c>'den türetilir.</summary>
    private sealed record LeadRecord(string LeadId, string? PrimarySignal, string IntentLevel, LeadDetailDto Detail);
}
