using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Application.Research;
using Microsoft.EntityFrameworkCore;

namespace LeadDiscovery.Infrastructure.Persistence.Repositories;

/// <summary>
/// Database-backed job queue for the background worker. It deliberately spans tenants (a worker serves every
/// user) and is never used by request handling. <c>Status</c> and <c>StartedAt</c> are concurrency tokens, so a
/// claim is an optimistic compare-and-set: of several workers claiming the same row exactly one succeeds.
/// </summary>
public sealed class ResearchJobDispatcher(AppDbContext dbContext) : IResearchJobDispatcher
{
    private const int ClaimBatch = 5;

    public async Task<ResearchJobExecution?> ClaimNextAsync(
        DateTimeOffset now,
        TimeSpan lease,
        CancellationToken cancellationToken)
    {
        var queued = ResearchJobStatus.Queued.ToString();
        var running = ResearchJobStatus.Running.ToString();
        var expiredBefore = now - lease;

        // Queued jobs, plus Running jobs whose lease expired (the worker that held them is gone).
        var candidates = await dbContext.ResearchJobs
            .Where(job => job.Status == queued || (job.Status == running && job.StartedAt < expiredBefore))
            .OrderBy(job => job.CreatedAt)
            .Take(ClaimBatch)
            .ToListAsync(cancellationToken);

        foreach (var job in candidates)
        {
            job.Status = running;
            job.StartedAt = now;
            job.FinishedAt = null;
            job.Progress = 0;
            job.ErrorCode = null;
            job.ErrorRetryable = null;
            job.ErrorRetryAfter = null;
            job.ErrorMessage = null;
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (PersistenceConflictException)
            {
                // Another worker claimed it first.
                dbContext.Entry(job).State = EntityState.Detached;
                continue;
            }

            return new ResearchJobExecution(
                job.Id,
                job.OwnerUserId,
                job.CampaignId,
                job.Sources.Select(Enum.Parse<SourceType>).ToArray(),
                now);
        }

        return null;
    }

    public async Task CompleteAsync(
        ResearchJobExecution execution,
        ResearchJobResult result,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var running = ResearchJobStatus.Running.ToString();
        var job = await dbContext.ResearchJobs.SingleOrDefaultAsync(
            item => item.Id == execution.JobId
                && item.OwnerUserId == execution.OwnerUserId
                && item.Status == running
                && item.StartedAt == execution.StartedAt,
            cancellationToken);
        if (job is null)
            return; // Lease lost, or the job was deleted with its campaign.

        job.Status = result.Status.ToString();
        job.Progress = result.Progress;
        job.FinishedAt = now;
        job.ErrorCode = result.ErrorCode?.ToString();
        job.ErrorRetryable = result.ErrorCode is null ? null : result.Retryable;
        job.ErrorRetryAfter = result.RetryAfter;
        job.ErrorMessage = result.ErrorCode is { } code ? ResearchJobErrors.Message(code) : null;
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            // Lease lost between the read and the write; the new owner reports the outcome.
        }
    }
}
