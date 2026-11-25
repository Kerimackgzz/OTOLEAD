using LeadDiscovery.Application.Usage;
using LeadDiscovery.Domain.Research;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LeadDiscovery.Infrastructure.Persistence.Repositories;

/// <summary>
/// Ölçümü kendi kısa ömürlü DbContext'iyle (ayrı kapsam) yazar, bu yüzden çağıran iş birimini (UnitOfWork) etkilemez.
/// Geçerli <see cref="UsageContext"/> yoksa kayıt atlanır. Veritabanı hatası yalnız tür adıyla loglanır ve yutulur:
/// bir ölçüm kaydı yüzünden araştırma işi asla başarısız olmaz.
/// </summary>
public sealed partial class DbUsageRecorder(
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<DbUsageRecorder>? logger = null) : IUsageRecorder
{
    public async Task RecordAsync(UsageRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        var scope = UsageContext.Current;
        if (scope is null)
            return;

        try
        {
            await using var serviceScope = scopes.CreateAsyncScope();
            var db = serviceScope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.UsageEntries.Add(new UsageEntry
            {
                Id = Guid.NewGuid(),
                OwnerUserId = scope.OwnerUserId,
                CampaignId = scope.CampaignId,
                JobId = scope.JobId,
                Kind = record.Kind.ToString(),
                Operation = Truncate(record.Operation, 80),
                Provider = Truncate(record.Provider, 40),
                Model = record.Model is null ? null : Truncate(record.Model, 80),
                InputTokens = Math.Max(0, record.InputTokens),
                OutputTokens = Math.Max(0, record.OutputTokens),
                CostUsd = Math.Max(0m, record.CostUsd),
                IsMock = record.IsMock,
                CreatedAt = time.GetUtcNow()
            });
            // Not cancelled together with the caller: the paid call already happened and must stay on the books.
            await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            if (logger is not null)
                LogStoreFailed(logger, exception.GetType().Name);
        }
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Kullanım kaydı yazılamadı (istisnaTürü={ExceptionType}).")]
    private static partial void LogStoreFailed(ILogger logger, string exceptionType);

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
