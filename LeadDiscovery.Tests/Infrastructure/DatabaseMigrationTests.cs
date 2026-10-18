using LeadDiscovery.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace LeadDiscovery.Tests.Infrastructure;

public sealed class DatabaseMigrationTests
{
    [Fact]
    public void MigrationOnStartupIsOffUnlessConfiguredAndOnForLocalDevelopment()
    {
        var root = FindRoot();
        var shared = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "LeadDiscovery.Web", "appsettings.json")));
        var development = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "LeadDiscovery.Web", "appsettings.Development.json")));

        Assert.False(shared.RootElement.GetProperty("Database").GetProperty("MigrateOnStartup").GetBoolean());
        Assert.True(development.RootElement.GetProperty("Database").GetProperty("MigrateOnStartup").GetBoolean());
    }

    [Fact]
    public void AFailedStartupMigrationStopsTheHostWithoutLoggingConnectionDetails()
    {
        const string secret = "SuperSecretPw123";
        const string host = "198.51.100.77";
        var sink = new CapturingLogs();
        using var factory = new MigratingFactory(
            $"Host={host};Port=1;Database=secret_database;Username=secret_user;Password={secret};Timeout=2;Command Timeout=2",
            sink);

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("Database migration failed on startup", exception.ToString(), StringComparison.Ordinal);
        foreach (var text in sink.Entries.Append(exception.ToString()))
        {
            Assert.DoesNotContain(secret, text, StringComparison.Ordinal);
            Assert.DoesNotContain(host, text, StringComparison.Ordinal);
            Assert.DoesNotContain("secret_user", text, StringComparison.Ordinal);
            Assert.DoesNotContain("secret_database", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task AnEmptyDatabaseIsMigratedByTheFirstStartupOnCiPostgreSql()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            return;

        var databaseName = $"leaddiscovery_startup_{Guid.NewGuid():N}";
        var admin = new NpgsqlConnectionStringBuilder(connectionString);
        var target = new NpgsqlConnectionStringBuilder(connectionString) { Database = databaseName };
        await Execute(admin, $"CREATE DATABASE \"{databaseName}\"");
        try
        {
            // The first host start applies every migration to the empty database; the first request already works.
            for (var start = 0; start < 2; start++)
            {
                await using var factory = new MigratingFactory(target.ConnectionString, new CapturingLogs());
                using var client = factory.CreateClient();
                using var response = await client.GetAsync("/account/login");
                Assert.True(response.IsSuccessStatusCode, $"Start {start + 1} returned {(int)response.StatusCode}.");

                await using var scope = factory.Services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.Empty(await db.Database.GetPendingMigrationsAsync());
                Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
                Assert.Equal(0, await db.Users.CountAsync());
            }
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await Execute(admin, $"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE)");
        }
    }

    private static async Task Execute(NpgsqlConnectionStringBuilder connection, string sql)
    {
        await using var admin = new NpgsqlConnection(connection.ConnectionString);
        await admin.OpenAsync();
        await using var command = new NpgsqlCommand(sql, admin);
        await command.ExecuteNonQueryAsync();
    }

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "LeadDiscovery.sln")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("Solution root not found.");
    }

    /// <summary>The production host on a real Npgsql connection with migration on startup switched on.</summary>
    private sealed class MigratingFactory(string connectionString, CapturingLogs logs) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
            builder.UseSetting("Database:MigrateOnStartup", "true");
            builder.UseSetting("ResearchJobs:Worker:Enabled", "false");
            builder.ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                logging.SetMinimumLevel(LogLevel.Trace);
                logging.AddProvider(logs);
            });
        }
    }

    private sealed class CapturingLogs : ILoggerProvider, ILogger
    {
        private readonly List<string> _entries = [];

        public IReadOnlyList<string> Entries
        {
            get
            {
                lock (_entries)
                    return _entries.ToArray();
            }
        }

        public ILogger CreateLogger(string categoryName) => this;

        public void Dispose()
        {
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var text = $"[{logLevel}] " + formatter(state, exception) + exception;
            lock (_entries)
                _entries.Add(text);
        }
    }
}
