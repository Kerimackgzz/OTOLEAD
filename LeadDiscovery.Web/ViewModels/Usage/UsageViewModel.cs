using System.Globalization;
using LeadDiscovery.Application.Usage;

namespace LeadDiscovery.Web.ViewModels.Usage;

/// <summary>Maliyet gösterimi ayarları (<c>Usage</c> bölümü). Kur yalnızca TL gösterimi içindir.</summary>
public sealed class UsageDisplayOptions
{
    public const string SectionName = "Usage";

    /// <summary>1 USD kaç TL (elle güncellenir; canlı kur çekilmez).</summary>
    public decimal UsdTryRate { get; set; } = 40m;
}

public sealed record UsageTotalsView(string Calls, string SearchQueries, string TokensIn, string TokensOut, string TokensTotal, string Usd, string Try, bool HasMock);

public sealed record UsageJobRow(string CampaignName, Guid CampaignId, string StatusLabel, string StatusKey, string CreatedText, UsageTotalsView Totals);

public sealed record UsageCampaignRow(string CampaignName, Guid CampaignId, UsageTotalsView Totals);

public sealed class UsageViewModel
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public required UsageTotalsView Overall { get; init; }

    public required UsageTotalsView Today { get; init; }

    public required IReadOnlyList<UsageCampaignRow> Campaigns { get; init; }

    public required IReadOnlyList<UsageJobRow> Jobs { get; init; }

    public required string RateText { get; init; }

    public static UsageViewModel From(UsageReport report, decimal usdTryRate)
    {
        ArgumentNullException.ThrowIfNull(report);
        return new UsageViewModel
        {
            Overall = View(report.Overall, usdTryRate),
            Today = View(report.Today, usdTryRate),
            Campaigns = report.Campaigns
                .Select(campaign => new UsageCampaignRow(campaign.CampaignName, campaign.CampaignId, View(campaign.Totals, usdTryRate)))
                .ToList(),
            Jobs = report.Jobs
                .Select(job => new UsageJobRow(
                    job.CampaignName,
                    job.CampaignId,
                    StatusLabel(job.Status),
                    job.Status,
                    job.CreatedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm", Tr),
                    View(job.Totals, usdTryRate)))
                .ToList(),
            RateText = usdTryRate.ToString("0.00", Tr)
        };
    }

    public static UsageTotalsView View(UsageTotals totals, decimal usdTryRate) => new(
        totals.LlmCalls.ToString("N0", Tr),
        totals.SearchQueries.ToString("N0", Tr),
        totals.InputTokens.ToString("N0", Tr),
        totals.OutputTokens.ToString("N0", Tr),
        totals.TotalTokens.ToString("N0", Tr),
        Money(totals.CostUsd, "$"),
        Money(totals.CostUsd * usdTryRate, "₺"),
        totals.HasMock);

    private static string Money(decimal amount, string symbol)
    {
        // Sub-cent amounts are the norm here (a few cents per research job), so show enough decimals.
        var format = amount == 0m ? "0.00" : amount < 0.01m ? "0.0000" : "0.00";
        return symbol == "$" ? $"${amount.ToString(format, Tr)}" : $"{amount.ToString(format, Tr)} ₺";
    }

    private static string StatusLabel(string status) => status switch
    {
        "Queued" => "Sırada",
        "Running" => "Çalışıyor",
        "Completed" => "Tamamlandı",
        "Failed" => "Başarısız",
        "Blocked" => "Engellendi",
        "Cancelled" => "İptal edildi",
        _ => status
    };
}
