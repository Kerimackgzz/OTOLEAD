using LeadDiscovery.Application.Abstractions.Authentication;
using LeadDiscovery.Application.Usage;
using Microsoft.Extensions.Options;

namespace LeadDiscovery.Web.ViewModels.Usage;

/// <summary>
/// Maliyet sayfasının tek bağımlılığı: oturumdaki kullanıcının harcama özetini okur ve görünüm modeline çevirir.
/// Denetleyicide iş mantığı olmaz (bkz. diğer sunucular: <c>WorkspacePresenter</c>).
/// </summary>
public sealed class UsagePresenter(
    ICurrentUser currentUser,
    IUsageReportRepository reports,
    IOptions<UsageDisplayOptions> options,
    TimeProvider time)
{
    private const int MaxJobs = 50;

    public async Task<UsageViewModel> BuildAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var todayStart = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        var report = await reports.GetReportAsync(currentUser.UserId, todayStart, MaxJobs, cancellationToken);
        var rate = options.Value.UsdTryRate > 0 ? options.Value.UsdTryRate : 1m;
        return UsageViewModel.From(report, rate);
    }
}
