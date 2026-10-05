using System.Globalization;
using System.Text.Json;

namespace LeadDiscovery.Web.ViewModels.Adapters.Demo;

/// <summary>
/// Bellek içi DEMO veri kaynağı. Backend/AI bağlı DEĞİLDİR: veriler <c>demo-workspace.v0.json</c> içindeki
/// kurgusal fixture'dan gelir, oluşturulan/onaylanan kayıtlar yalnızca uygulama yeniden başlayana dek yaşar.
/// Skoru burada hesaplamayız; fixture'daki (backend'den geliyormuş gibi) hazır skor kullanılır.
/// </summary>
public sealed class DemoWorkspaceDataSource : IWorkspaceDataSource
{
    public const string FixturePath = "ViewModels/Adapters/Demo/demo-workspace.v0.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    // Arama sunucu kültüründen bağımsız olsun: "DÖVİZ" her ortamda "döviz" ile eşleşmeli.
    private static readonly CompareInfo TurkishCompare = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    private readonly object _gate = new();
    private readonly TimeProvider _time;
    private readonly List<CampaignDto> _campaigns;
    private readonly Dictionary<string, ProductInputDto> _products;
    private readonly Dictionary<string, IcpProposalDto> _proposals;
    private readonly Dictionary<string, ApprovedIcpDto> _approved;
    private readonly Dictionary<string, List<LeadDetailDto>> _leads;
    private int _nextCampaign = 1;

    public DemoWorkspaceDataSource(Stream fixture, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        var data = JsonSerializer.Deserialize<Fixture>(fixture, JsonOptions)
                   ?? throw new InvalidOperationException("Demo fixture okunamadı.");

        _campaigns = data.Campaigns.ToList();
        _products = data.Products.ToDictionary(p => p.CampaignId, p => p.Product);
        _proposals = data.IcpProposals.ToDictionary(p => p.CampaignId);
        _approved = data.ApprovedIcps.ToDictionary(a => a.CampaignId, a => a.Approved);
        _leads = data.Leads.ToDictionary(l => l.CampaignId, l => l.Items.ToList());
    }

    public bool IsDemo => true;

    public Task<IReadOnlyList<CampaignDto>> GetCampaignsAsync(CancellationToken ct = default)
    {
        lock (_gate)
        {
            IReadOnlyList<CampaignDto> list = _campaigns.OrderByDescending(c => c.CreatedAt).ToList();
            return Task.FromResult(list);
        }
    }

    public Task<CampaignDto?> GetCampaignAsync(string campaignId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult(_campaigns.FirstOrDefault(c => c.Id == campaignId));
    }

    public Task<ProductInputDto?> GetProductAsync(string campaignId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult(_products.GetValueOrDefault(campaignId));
    }

    public Task<CampaignDto> CreateCampaignAsync(ProductInputDto product, bool proposeIcp, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var id = $"cmp-demo-new-{_nextCampaign++}";
            var stored = product with { Id = $"prd-{id}" };
            var campaign = new CampaignDto(id, stored.Name, stored.Name, stored.SalesModel, stored.Country,
                "IcpDraft", _time.GetUtcNow(), 0, true);

            _campaigns.Add(campaign);
            _products[id] = stored;
            _proposals[id] = proposeIcp ? DemoIcpFactory.Propose(id, stored) : DemoIcpFactory.Manual(id);
            return Task.FromResult(campaign);
        }
    }

    public Task UpdateProductAsync(string campaignId, ProductInputDto product, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var index = _campaigns.FindIndex(c => c.Id == campaignId);
            if (index < 0) throw new KeyNotFoundException($"Kampanya bulunamadı: {campaignId}");

            var stored = product with { Id = _products[campaignId].Id };
            _products[campaignId] = stored;
            _campaigns[index] = _campaigns[index] with
            {
                ProductName = stored.Name,
                SalesModel = stored.SalesModel,
                Country = stored.Country
            };
            return Task.CompletedTask;
        }
    }

    public Task<IcpProposalDto?> GetIcpProposalAsync(string campaignId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult(_proposals.GetValueOrDefault(campaignId));
    }

    public Task<ApprovedIcpDto?> GetApprovedIcpAsync(string campaignId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult(_approved.GetValueOrDefault(campaignId));
    }

    public Task<ApprovedIcpDto> ApproveIcpAsync(string campaignId, ApproveIcpRequestDto request, CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (!_proposals.TryGetValue(campaignId, out var proposal) || proposal.Id != request.ProposalId)
                throw new KeyNotFoundException($"ICP önerisi bulunamadı: {request.ProposalId}");

            var baseline = new IcpCriteriaDto(proposal.Segments, proposal.Countries, proposal.Industries,
                proposal.SubIndustries, proposal.CompanySizes, proposal.JobTitles, proposal.Interests,
                proposal.PositiveKeywords, proposal.NegativeKeywords);

            var revision = _approved.TryGetValue(campaignId, out var previous) ? previous.Revision + 1 : 1;
            var approved = new ApprovedIcpDto(
                proposal.Id,
                new IcpEditsDto(Diff(request.Criteria, baseline), Diff(baseline, request.Criteria)),
                _time.GetUtcNow(),
                request.Criteria,
                revision);

            _approved[campaignId] = approved;

            var index = _campaigns.FindIndex(c => c.Id == campaignId);
            if (index >= 0 && _campaigns[index].Status == "IcpDraft")
                _campaigns[index] = _campaigns[index] with { Status = "IcpApproved" };

            return Task.FromResult(approved);
        }
    }

    public async Task<LeadPageDto> GetLeadsAsync(string campaignId, LeadQuery query, CancellationToken ct = default)
    {
        // Yükleniyor / hata durumlarını sınamak için: ?demoState=slow | error (gerçek API'de yok sayılır).
        if (string.Equals(query.DemoState, "slow", StringComparison.OrdinalIgnoreCase))
            await Task.Delay(TimeSpan.FromMilliseconds(1500), ct);
        if (string.Equals(query.DemoState, "error", StringComparison.OrdinalIgnoreCase))
            throw new DataSourceUnavailableException("DEMO: hata durumu isteğiyle üretilen yapay hata.");

        List<LeadDetailDto> all;
        lock (_gate) all = _leads.TryGetValue(campaignId, out var list) ? list.ToList() : new List<LeadDetailDto>();

        var facets = new LeadFacetsDto(
            Distinct(all.Select(l => l.Candidate.SourceType)),
            Distinct(all.Select(l => l.Candidate.Industry)),
            Distinct(all.Select(l => l.Candidate.Location)));

        var filtered = all.Where(l => Matches(l, query));
        var sorted = query.Sort switch
        {
            "score_asc" => filtered.OrderBy(l => l.Score.TotalScore).ThenBy(Name, StringComparer.OrdinalIgnoreCase),
            "name_asc" => filtered.OrderBy(Name, StringComparer.OrdinalIgnoreCase),
            "date_desc" => filtered.OrderByDescending(l => l.Candidate.CollectedAt).ThenBy(Name, StringComparer.OrdinalIgnoreCase),
            _ => filtered.OrderByDescending(l => l.Score.TotalScore).ThenBy(Name, StringComparer.OrdinalIgnoreCase)
        };

        var ordered = sorted.ToList();
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var pages = Math.Max(1, (int)Math.Ceiling(ordered.Count / (double)pageSize));
        var page = Math.Clamp(query.Page, 1, pages);

        var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).Select(ToListItem).ToList();
        return new LeadPageDto(items, page, pageSize, ordered.Count, facets);
    }

    public Task<LeadDetailDto?> GetLeadAsync(string campaignId, string leadId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var lead = _leads.TryGetValue(campaignId, out var list) ? list.FirstOrDefault(l => l.Id == leadId) : null;
            return Task.FromResult(lead);
        }
    }

    private static string Name(LeadDetailDto lead) => lead.Candidate.DisplayName;

    private static bool Matches(LeadDetailDto lead, LeadQuery q)
    {
        var score = lead.Score.TotalScore;
        if (score < q.MinScore || score > q.MaxScore) return false;
        if (q.ReviewRequiredOnly && !lead.ReviewRequired) return false;
        if (!In(q.Categories, lead.Score.Category)) return false;
        if (!In(q.Platforms, lead.Candidate.SourceType)) return false;
        if (!In(q.Industries, lead.Candidate.Industry)) return false;
        if (!In(q.Locations, lead.Candidate.Location)) return false;

        if (!string.IsNullOrWhiteSpace(q.Text))
        {
            var text = q.Text.Trim();
            var haystack = new[]
            {
                lead.Candidate.DisplayName, lead.Candidate.CompanyName, lead.Candidate.SourceContext,
                lead.PrimarySignal, lead.AnalysisSummary
            }.Concat(lead.Candidate.PublicSignals);

            if (!haystack.Any(h => h is not null && TurkishCompare.IndexOf(h, text, CompareOptions.IgnoreCase) >= 0)) return false;
        }

        return true;
    }

    private static bool In(IReadOnlyList<string>? selected, string? value) =>
        selected is not { Count: > 0 } || (value is not null && selected.Contains(value, StringComparer.Ordinal));

    private static List<string> Distinct(IEnumerable<string?> values) =>
        values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!).Distinct().Order(StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: true)).ToList();

    private static LeadListItemDto ToListItem(LeadDetailDto d) => new(
        d.Id, d.Candidate,
        new LeadScoreSummaryDto(d.Score.TotalScore, d.Score.Category, d.Score.Confidence),
        d.PrimarySignal, d.AnalysisSummary, d.Analysis.IntentLevel, d.ReviewRequired, d.ReviewReason);

    /// <summary>a içinde olup b içinde olmayan değerler (alan bazında).</summary>
    private static IcpCriteriaDto Diff(IcpCriteriaDto a, IcpCriteriaDto b) => new(
        Minus(a.Segments, b.Segments), Minus(a.Countries, b.Countries), Minus(a.Industries, b.Industries),
        Minus(a.SubIndustries, b.SubIndustries), Minus(a.CompanySizes, b.CompanySizes), Minus(a.JobTitles, b.JobTitles),
        Minus(a.Interests, b.Interests), Minus(a.PositiveKeywords, b.PositiveKeywords), Minus(a.NegativeKeywords, b.NegativeKeywords));

    private static List<string> Minus(IReadOnlyList<string> a, IReadOnlyList<string> b) =>
        a.Where(x => !b.Contains(x, StringComparer.OrdinalIgnoreCase)).ToList();

    private sealed record Fixture(
        List<CampaignDto> Campaigns,
        List<ProductEntry> Products,
        List<IcpProposalDto> IcpProposals,
        List<ApprovedEntry> ApprovedIcps,
        List<LeadsEntry> Leads);

    private sealed record ProductEntry(string CampaignId, ProductInputDto Product);
    private sealed record ApprovedEntry(string CampaignId, ApprovedIcpDto Approved);
    private sealed record LeadsEntry(string CampaignId, List<LeadDetailDto> Items);
}
