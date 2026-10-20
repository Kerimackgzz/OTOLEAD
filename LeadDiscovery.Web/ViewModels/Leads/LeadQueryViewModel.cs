using System.Globalization;
using System.Text;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Common;

namespace LeadDiscovery.Web.ViewModels.Leads;

/// <summary>Paylaşılabilir v1 lead filtre ve sıralama durumu.</summary>
public sealed class LeadQueryViewModel
{
    public const int DefaultPageSize = 20;

    public int? MinScore { get; set; }
    public int? MaxScore { get; set; }
    public List<string> Category { get; set; } = [];
    public List<string> Platform { get; set; } = [];
    public List<string> Industry { get; set; } = [];
    public List<string> Location { get; set; } = [];
    public string? Q { get; set; }
    public string? PrefilterDecision { get; set; }
    public string? Sort { get; set; } = "score_desc";
    public int Page { get; set; } = 1;
    public string? Selected { get; set; }

    /// <summary>Az önce başlatılan araştırma işinin kimliği (yönlendirme sonrası durum bildirimi için); filtre değildir.</summary>
    public string? Job { get; set; }

    /// <summary>Yalnızca DEMO: yükleniyor ve hata durumlarını sınamak için.</summary>
    public string? DemoState { get; set; }

    public LeadQueryViewModel Normalize()
    {
        MinScore = MinScore is null ? null : Math.Clamp(MinScore.Value, 0, 100);
        MaxScore = MaxScore is null ? null : Math.Clamp(MaxScore.Value, 0, 100);
        if (MinScore is { } min && MaxScore is { } max && min > max)
            (MinScore, MaxScore) = (max, min);

        Category = Known(Category, ContractEnums.LeadCategory);
        Platform = Known(Platform, ContractEnums.SourceType);
        Industry = Clean(Industry);
        Location = Clean(Location);
        PrefilterDecision = ContractEnums.PrefilterDecision.Contains(PrefilterDecision ?? string.Empty, StringComparer.Ordinal)
            ? PrefilterDecision
            : null;

        var text = Q?.Trim();
        Q = string.IsNullOrWhiteSpace(text) ? null : text[..Math.Min(text.Length, 200)];
        Sort = ViewText.SortKeys.Contains(Sort ?? string.Empty, StringComparer.Ordinal) ? Sort : "score_desc";
        Page = Math.Max(1, Page);
        Job = Guid.TryParse(Job, out var job) ? job.ToString() : null;
        return this;
    }

    public int ActiveFilterCount =>
        (MinScore is not null || MaxScore is not null ? 1 : 0) + (Category.Count > 0 ? 1 : 0)
        + (Platform.Count > 0 ? 1 : 0) + (Industry.Count > 0 ? 1 : 0) + (Location.Count > 0 ? 1 : 0)
        + (Q is not null ? 1 : 0) + (PrefilterDecision is not null ? 1 : 0);

    public bool HasActiveFilters => ActiveFilterCount > 0;

    public LeadQuery ToQuery(int pageSize = DefaultPageSize) => new(
        MinScore: MinScore, MaxScore: MaxScore, Category: Category, Platform: Platform, Industry: Industry,
        Location: Location, Q: Q, PrefilterDecision: PrefilterDecision, Sort: Sort ?? "score_desc", Page: Page,
        PageSize: pageSize, DemoState: DemoState);

    public string ToUrl(string path, int? page = null, string? sort = null, string? selected = null, bool clearFilters = false)
    {
        var sb = new StringBuilder();
        void Add(string key, string? value)
        {
            if (string.IsNullOrEmpty(value)) return;
            sb.Append(sb.Length == 0 ? '?' : '&').Append(key).Append('=').Append(Uri.EscapeDataString(value));
        }

        if (!clearFilters)
        {
            if (MinScore is { } min) Add("minScore", min.ToString(CultureInfo.InvariantCulture));
            if (MaxScore is { } max) Add("maxScore", max.ToString(CultureInfo.InvariantCulture));
            foreach (var value in Category) Add("category", value);
            foreach (var value in Platform) Add("platform", value);
            foreach (var value in Industry) Add("industry", value);
            foreach (var value in Location) Add("location", value);
            Add("q", Q);
            Add("prefilterDecision", PrefilterDecision);
        }

        var effectiveSort = sort ?? Sort;
        if (effectiveSort is not (null or "score_desc")) Add("sort", effectiveSort);
        if (page is > 1) Add("page", page.Value.ToString(CultureInfo.InvariantCulture));
        Add("selected", selected);
        Add("demoState", DemoState);
        return path + sb;
    }

    private static List<string> Known(List<string>? values, IReadOnlyList<string> allowed) =>
        Clean(values).Where(value => allowed.Contains(value, StringComparer.Ordinal)).ToList();

    private static List<string> Clean(List<string>? values) =>
        (values ?? []).Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal).ToList();
}
