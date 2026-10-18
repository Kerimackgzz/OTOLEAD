using LeadDiscovery.Application.Research;
using LeadDiscovery.Web.Authentication;
using Microsoft.Extensions.Options;

namespace LeadDiscovery.Web.Workers;

public sealed class ResearchJobWorkerOptions
{
    /// <summary>Set <c>ResearchJobs:Worker:Enabled=false</c> to keep jobs <c>Queued</c> (tests, API-only hosts).</summary>
    public bool Enabled { get; set; } = true;

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>A <c>Running</c> job older than this is assumed orphaned (the worker died) and is claimed again.</summary>
    public TimeSpan Lease { get; set; } = TimeSpan.FromMinutes(10);
}

/// <summary>
/// Runs <c>Queued</c> research jobs: claim (<c>Queued -> Running</c>), run as the job owner, then record the
/// terminal state (<c>Completed</c>, <c>Failed</c> or <c>Blocked</c>) in a fresh scope so a dirty context from a
/// failed run can never block the final status. Jobs are processed one at a time per worker; several workers are
/// safe because claiming is an optimistic compare-and-set. DEMO: the only working source is the mock source.
/// </summary>
public sealed partial class ResearchJobWorker(
    IServiceScopeFactory scopes,
    TimeProvider timeProvider,
    IOptions<ResearchJobWorkerOptions> options,
    ILogger<ResearchJobWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
            return;

        while (!stoppingToken.IsCancellationRequested)
        {
            var worked = false;
            try
            {
                worked = await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // Only the type: exception texts may contain tenant data.
                LogLoopFailure(logger, exception.GetType().Name);
            }

            if (worked)
                continue;

            try
            {
                await Task.Delay(options.Value.PollInterval, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>Claims and runs at most one job. Returns false when nothing was queued.</summary>
    public async Task<bool> RunOnceAsync(CancellationToken cancellationToken)
    {
        ResearchJobExecution? execution;
        await using (var claimScope = scopes.CreateAsyncScope())
        {
            execution = await claimScope.ServiceProvider.GetRequiredService<IResearchJobDispatcher>()
                .ClaimNextAsync(timeProvider.GetUtcNow(), options.Value.Lease, cancellationToken);
        }

        if (execution is null)
            return false;

        ResearchJobResult result;
        try
        {
            await using var runScope = scopes.CreateAsyncScope();
            runScope.ServiceProvider.GetRequiredService<BackgroundUserContext>().RunAs(execution.OwnerUserId);
            result = await runScope.ServiceProvider.GetRequiredService<IResearchJobRunner>()
                .RunAsync(execution, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogJobFailure(logger, execution.JobId, exception.GetType().Name);
            result = new ResearchJobResult(
                ResearchJobStatus.Failed,
                null,
                ResearchJobErrorCode.TransientProviderFailure,
                true,
                null,
                0);
        }

        await using var finishScope = scopes.CreateAsyncScope();
        await finishScope.ServiceProvider.GetRequiredService<IResearchJobDispatcher>()
            .CompleteAsync(execution, result, timeProvider.GetUtcNow(), cancellationToken);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Research job worker iteration failed with {ExceptionType}.")]
    private static partial void LogLoopFailure(ILogger logger, string exceptionType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Research job {JobId} failed unexpectedly with {ExceptionType}.")]
    private static partial void LogJobFailure(ILogger logger, Guid jobId, string exceptionType);
}
