using System.Diagnostics;
using LeadDiscovery.Web.ViewModels.Common;
using LeadDiscovery.Web.ViewModels.Leads;

namespace LeadDiscovery.Web.ViewModels.Adapters;

/// <summary>
/// Lead çalışma ekranının (filtreler, liste, detay) ViewModel'lerini hazırlar.
/// <list type="bullet">
/// <item>Bulunamayan kampanya/aday (404: eksik veya başka kiracının kaydı) <c>null</c> döner.</item>
/// <item>401/403 <see cref="ContractProblemException"/> olarak yukarı taşınır; <see cref="ContractProblemsAttribute"/> sayfaya çevirir.</item>
/// <item>Veri kaynağı hataları ve tutarsız yanıtlar <see cref="LeadListState.Error"/> durumuna çevrilir. Sunucunun hata metni
/// (<c>detail</c>, istisna iletisi) kullanıcıya ASLA gösterilmez; yalnızca sabit Türkçe metin ve başvuru kodu gösterilir.</item>
/// </list>
/// </summary>
public sealed class LeadWorkspacePresenter
{
    public const string ListUnavailableMessage = LeadProblemMessages.Unavailable;

    private readonly IWorkspaceDataSource _data;

    public LeadWorkspacePresenter(IWorkspaceDataSource data) => _data = data;

    public async Task<LeadWorkspaceViewModel?> LeadWorkspaceAsync(string campaignId, LeadQueryViewModel query, CancellationToken ct = default)
    {
        var campaign = await OrNull(() => _data.GetCampaignAsync(campaignId, ct));
        if (campaign is null) return null;

        query.Normalize();
        var header = WorkspaceMapper.ToHeader(campaign, CampaignStep.Results);

        try
        {
            var page = await _data.GetLeadsAsync(campaignId, query.ToQuery(), ct);

            // Sayfa numarası sonuç sayısını aşıyorsa (filtre daraldı, bağlantı eskidi) son sayfaya düşülür.
            if (page.Items.Count == 0 && page.TotalCount > 0 && query.Page > 1)
            {
                query.Page = Math.Max(1, (int)Math.Ceiling(page.TotalCount / (double)page.PageSize));
                page = await _data.GetLeadsAsync(campaignId, query.ToQuery(), ct);
            }

            var selectedId = page.Items.Any(i => i.LeadId == query.Selected)
                ? query.Selected
                : page.Items.Count > 0 ? page.Items[0].LeadId : null;

            LeadDetailViewModel? selected = null;
            string? selectedError = null;
            if (selectedId is not null)
            {
                try
                {
                    var detail = await OrNull(() => _data.GetLeadAsync(campaignId, selectedId, ct));
                    if (detail is not null) selected = LeadMapper.ToDetail(detail);
                }
                catch (Exception ex) when (ex is DataSourceUnavailableException or InvalidDataException)
                {
                    // Liste yine gösterilir; yalnızca sağ panel güvenli bir iletiyle dolar.
                    selectedError = LeadProblemMessages.DetailUnavailable;
                }
            }

            var rows = page.Items
                .Select((item, i) => LeadMapper.ToRow(item, (page.Page - 1) * page.PageSize + i + 1, selectedId))
                .ToList();

            // Facet'ler filtrelenmemiş kampanya kümesini temsil eder (v1 §10): her aday tam bir kaynak türüne sahip olduğundan
            // toplamları kampanyadaki aday sayısıdır. Filtreyle sonuç boşsa bu "aday yok" değil "eşleşme yok" demektir.
            var campaignHasLeads = page.Facets.Platforms.Sum(p => p.Count) > 0;
            var state = page.TotalCount > 0
                ? LeadListState.Ready
                : campaignHasLeads && query.HasActiveFilters ? LeadListState.NoMatches : LeadListState.NoData;

            var research = await ResearchStatusAsync(campaignId, query.Job, ct);

            return new LeadWorkspaceViewModel
            {
                Header = header,
                Query = query,
                CanStartResearch = campaign.IcpStatus == "Approved",
                Research = research,
                State = state,
                Rows = rows,
                TotalCount = page.TotalCount,
                Page = page.Page,
                PageSize = page.PageSize,
                UnfilteredCount = page.Facets.Platforms.Sum(p => p.Count),
                PlatformOptions = LeadMapper.ToOptions(
                    page.Facets.Platforms, query.Platform, value => ViewText.SourceType(value, _data.IsDemo)),
                IndustryOptions = LeadMapper.ToOptions(page.Facets.Industries, query.Industry),
                LocationOptions = LeadMapper.ToOptions(page.Facets.Locations, query.Location),
                Selected = selected,
                SelectedError = selectedError,
                IsDemo = _data.IsDemo
            };
        }
        catch (Exception ex) when (ex is DataSourceUnavailableException or InvalidDataException
                                       || ex is ContractProblemException { Kind: ProblemKind.Validation })
        {
            return new LeadWorkspaceViewModel
            {
                Header = header,
                Query = query,
                State = LeadListState.Error,
                ErrorMessage = ex is ContractProblemException problem ? LeadProblemMessages.For(problem.Kind) : LeadProblemMessages.Unavailable,
                ErrorReference = Reference(ex),
                IsDemo = _data.IsDemo
            };
        }
    }

    /// <summary>
    /// Sağ panel parçası için aday ayrıntısı. Aday yoksa (veya başka kiracınınsa) null. Veri kaynağı sorunu
    /// <see cref="DataSourceUnavailableException"/> olarak döner; denetleyici 503 verir, ham iletiyi sızdırmaz.
    /// </summary>
    public async Task<LeadDetailViewModel?> LeadDetailAsync(string campaignId, string leadId, CancellationToken ct = default)
    {
        var detail = await OrNull(() => _data.GetLeadAsync(campaignId, leadId, ct));
        if (detail is null) return null;

        try
        {
            return LeadMapper.ToDetail(detail);
        }
        catch (InvalidDataException ex)
        {
            throw new DataSourceUnavailableException("Aday ayrıntısı tutarsız.", ex);
        }
    }

    /// <summary>Verilen iş kimliğinin durumu. İş yoksa/okunamıyorsa null: sayfa işi bildirmeden çalışmaya devam eder.</summary>
    private async Task<ResearchStatusViewModel?> ResearchStatusAsync(string campaignId, string? jobId, CancellationToken ct)
    {
        if (jobId is null) return null;
        try
        {
            var job = await _data.GetResearchJobAsync(campaignId, jobId, ct);
            return ResearchMessages.ToStatus(job);
        }
        catch (ContractProblemException problem) when (problem.Kind == ProblemKind.NotFound)
        {
            return null;
        }
        catch (DataSourceUnavailableException)
        {
            return null;
        }
    }

    private static string Reference(Exception ex) =>
        (ex as ContractProblemException)?.TraceId ?? Activity.Current?.Id ?? Guid.NewGuid().ToString("N")[..12];

    /// <summary>404'ü null'a çevirir; 401/403 ve diğer hatalar yukarı taşınır. Çağrı <c>try</c> içinde yapılır: senkron fırlatılan 404 de yakalanır.</summary>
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
