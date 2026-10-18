using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace LeadDiscovery.Infrastructure.Persistence;

/// <summary>
/// Optional "apply pending EF migrations when the host starts" (setting <see cref="SettingName"/>, default off).
/// It exists so a fresh PostgreSQL (local demo, smoke test) needs no separate <c>dotnet ef database update</c>.
/// If migrating fails the host does not start; the error carries only the exception type, never the connection
/// string, host name, password or the provider's message. EF Core takes a database lock while migrating, so several
/// instances starting together are safe.
/// </summary>
public static partial class DatabaseMigration
{
    public const string SettingName = "Database:MigrateOnStartup";

    public static async Task ApplyPendingMigrationsAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("LeadDiscovery.DatabaseMigration");
        try
        {
            // A dedicated context with EF/Npgsql logging switched off: their connection-error lines name the database and
            // server, so only this class's own sanitized messages may reach the logs while migrating.
            var connectionString = scope.ServiceProvider.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is required.");
            await using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(connectionString)
                .UseLoggerFactory(NullLoggerFactory.Instance)
                .Options);
            var database = context.Database;
            var pending = await database.GetPendingMigrationsAsync(cancellationToken);
            var pendingCount = pending.Count();
            LogApplying(logger, pendingCount);
            await database.MigrateAsync(cancellationToken);
            LogApplied(logger);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            var exceptionType = exception.GetType().Name;
            LogFailed(logger, exceptionType);
            throw new InvalidOperationException(
                $"Database migration failed on startup ({exceptionType}). "
                + "Connection details are intentionally not logged; check the database and its credentials.");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying {PendingCount} pending database migration(s) on startup.")]
    private static partial void LogApplying(ILogger logger, int pendingCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Database is up to date.")]
    private static partial void LogApplied(ILogger logger);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Database migration failed on startup ({ExceptionType}); the host will not start.")]
    private static partial void LogFailed(ILogger logger, string exceptionType);
}
