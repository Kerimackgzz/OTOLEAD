namespace LeadDiscovery.Application.Usage;

public enum UsageKind
{
    Llm,
    Search
}

/// <summary>Tek bir ücretli çağrının ölçümü. Sahibi ve işi <see cref="UsageContext"/> belirler.</summary>
public sealed record UsageRecord(
    UsageKind Kind,
    string Operation,
    string Provider,
    string? Model,
    int InputTokens,
    int OutputTokens,
    decimal CostUsd,
    bool IsMock);

/// <summary>Çağrının hangi kullanıcıya, kampanyaya ve araştırma işine yazılacağı.</summary>
public sealed record UsageScope(Guid OwnerUserId, Guid? CampaignId, Guid? JobId);

/// <summary>
/// Ortam bağlamı: araştırma işi veya ICP önerisi başlarken <see cref="Begin"/> çağrılır, o akıştaki tüm LLM/arama
/// çağrıları ölçümünü bu kapsama yazar. Kapsam yoksa (ör. sahipsiz arka plan çağrısı) ölçüm kaydedilmez.
/// </summary>
public static class UsageContext
{
    private static readonly AsyncLocal<UsageScope?> Slot = new();

    public static UsageScope? Current => Slot.Value;

    public static IDisposable Begin(UsageScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        var previous = Slot.Value;
        Slot.Value = scope;
        return new Restore(previous);
    }

    private sealed class Restore(UsageScope? previous) : IDisposable
    {
        public void Dispose() => Slot.Value = previous;
    }
}

/// <summary>Ölçümü kalıcı hale getirir. Asla çağıranı bozmaz: kayıt hatası yutulur, iş devam eder.</summary>
public interface IUsageRecorder
{
    Task RecordAsync(UsageRecord record, CancellationToken cancellationToken);
}

public sealed class NullUsageRecorder : IUsageRecorder
{
    public Task RecordAsync(UsageRecord record, CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed record UsageTotals(
    int LlmCalls,
    int SearchQueries,
    long InputTokens,
    long OutputTokens,
    decimal CostUsd,
    bool HasMock)
{
    public static readonly UsageTotals Empty = new(0, 0, 0, 0, 0m, false);

    public long TotalTokens => InputTokens + OutputTokens;
}

public sealed record CampaignUsage(Guid CampaignId, string CampaignName, UsageTotals Totals);

public sealed record JobUsage(
    Guid JobId,
    Guid CampaignId,
    string CampaignName,
    string Status,
    DateTimeOffset CreatedAt,
    UsageTotals Totals);

public sealed record UsageReport(
    UsageTotals Overall,
    UsageTotals Today,
    IReadOnlyList<CampaignUsage> Campaigns,
    IReadOnlyList<JobUsage> Jobs);

/// <summary>Bir kullanıcının harcama özeti (yalnız kendi kayıtları).</summary>
public interface IUsageReportRepository
{
    Task<UsageReport> GetReportAsync(Guid ownerUserId, DateTimeOffset todayStartUtc, int maxJobs, CancellationToken cancellationToken);
}
