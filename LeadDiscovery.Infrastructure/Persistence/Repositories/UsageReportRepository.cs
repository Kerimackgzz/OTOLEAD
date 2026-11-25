using LeadDiscovery.Application.Usage;
using LeadDiscovery.Domain.Research;
using Microsoft.EntityFrameworkCore;

namespace LeadDiscovery.Infrastructure.Persistence.Repositories;

public sealed class UsageReportRepository(AppDbContext dbContext) : IUsageReportRepository
{
    private const string LlmKind = nameof(UsageKind.Llm);
    private const string SearchKind = nameof(UsageKind.Search);
    private const string DeletedCampaignName = "(silinmiş kampanya)";

    public async Task<UsageReport> GetReportAsync(
        Guid ownerUserId,
        DateTimeOffset todayStartUtc,
        int maxJobs,
        CancellationToken cancellationToken)
    {
        var entries = dbContext.UsageEntries.AsNoTracking().Where(entry => entry.OwnerUserId == ownerUserId);

        var overall = await TotalsAsync(entries, cancellationToken);
        var today = await TotalsAsync(entries.Where(entry => entry.CreatedAt >= todayStartUtc), cancellationToken);

        var campaignRows = await entries
            .Where(entry => entry.CampaignId != null)
            .GroupBy(entry => entry.CampaignId!.Value)
            .Select(group => new
            {
                Id = group.Key,
                LlmCalls = group.Count(entry => entry.Kind == LlmKind),
                SearchQueries = group.Count(entry => entry.Kind == SearchKind),
                Input = group.Sum(entry => (long)entry.InputTokens),
                Output = group.Sum(entry => (long)entry.OutputTokens),
                Cost = group.Sum(entry => entry.CostUsd),
                HasMock = group.Any(entry => entry.IsMock)
            })
            .ToListAsync(cancellationToken);
        var campaignNames = await dbContext.Campaigns.AsNoTracking()
            .Where(campaign => campaign.OwnerUserId == ownerUserId)
            .Select(campaign => new { campaign.Id, campaign.Name })
            .ToDictionaryAsync(campaign => campaign.Id, campaign => campaign.Name, cancellationToken);
        var campaigns = campaignRows
            .Select(row => new CampaignUsage(
                row.Id,
                campaignNames.GetValueOrDefault(row.Id, DeletedCampaignName),
                new UsageTotals(row.LlmCalls, row.SearchQueries, row.Input, row.Output, row.Cost, row.HasMock)))
            .OrderByDescending(campaign => campaign.Totals.CostUsd)
            .ThenBy(campaign => campaign.CampaignName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var jobs = await dbContext.ResearchJobs.AsNoTracking()
            .Where(job => job.OwnerUserId == ownerUserId)
            .OrderByDescending(job => job.CreatedAt)
            .Take(Math.Max(1, maxJobs))
            .Select(job => new { job.Id, job.CampaignId, job.Status, job.CreatedAt })
            .ToListAsync(cancellationToken);
        var jobIds = jobs.Select(job => (Guid?)job.Id).ToList();
        var jobRows = await entries
            .Where(entry => jobIds.Contains(entry.JobId))
            .GroupBy(entry => entry.JobId!.Value)
            .Select(group => new
            {
                Id = group.Key,
                LlmCalls = group.Count(entry => entry.Kind == LlmKind),
                SearchQueries = group.Count(entry => entry.Kind == SearchKind),
                Input = group.Sum(entry => (long)entry.InputTokens),
                Output = group.Sum(entry => (long)entry.OutputTokens),
                Cost = group.Sum(entry => entry.CostUsd),
                HasMock = group.Any(entry => entry.IsMock)
            })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var jobUsage = jobs
            .Select(job =>
            {
                var totals = jobRows.TryGetValue(job.Id, out var row)
                    ? new UsageTotals(row.LlmCalls, row.SearchQueries, row.Input, row.Output, row.Cost, row.HasMock)
                    : UsageTotals.Empty;
                return new JobUsage(
                    job.Id,
                    job.CampaignId,
                    campaignNames.GetValueOrDefault(job.CampaignId, DeletedCampaignName),
                    job.Status,
                    job.CreatedAt,
                    totals);
            })
            .ToList();

        return new UsageReport(overall, today, campaigns, jobUsage);
    }

    private static async Task<UsageTotals> TotalsAsync(IQueryable<UsageEntry> entries, CancellationToken cancellationToken)
    {
        var row = await entries
            .GroupBy(_ => 1)
            .Select(group => new
            {
                LlmCalls = group.Count(entry => entry.Kind == LlmKind),
                SearchQueries = group.Count(entry => entry.Kind == SearchKind),
                Input = group.Sum(entry => (long)entry.InputTokens),
                Output = group.Sum(entry => (long)entry.OutputTokens),
                Cost = group.Sum(entry => entry.CostUsd),
                HasMock = group.Any(entry => entry.IsMock)
            })
            .SingleOrDefaultAsync(cancellationToken);

        return row is null
            ? UsageTotals.Empty
            : new UsageTotals(row.LlmCalls, row.SearchQueries, row.Input, row.Output, row.Cost, row.HasMock);
    }
}
