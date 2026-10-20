using Npgsql;

namespace LeadDiscovery.Tests.Infrastructure;

/// <summary>
/// A throw-away PostgreSQL database for one test. Every PostgreSQL test gets its own, so tests can run in parallel
/// without migrating or sharing job queues in one database (that race made <c>relation "Products" already exists</c>
/// appear sporadically). <see cref="CreateAsync"/> returns <c>null</c> when no CI connection string is configured
/// (<c>ConnectionStrings__DefaultConnection</c>), which is how local runs skip these tests.
/// </summary>
internal sealed class PostgreSqlTestDatabase : IAsyncDisposable
{
    private readonly NpgsqlConnectionStringBuilder _admin;
    private readonly string _name;

    private PostgreSqlTestDatabase(NpgsqlConnectionStringBuilder admin, string name, string connectionString)
    {
        _admin = admin;
        _name = name;
        ConnectionString = connectionString;
    }

    public string ConnectionString { get; }

    public static async Task<PostgreSqlTestDatabase?> CreateAsync()
    {
        var configured = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(configured))
            return null;

        var admin = new NpgsqlConnectionStringBuilder(configured);
        var name = $"leaddiscovery_test_{Guid.NewGuid():N}";
        var target = new NpgsqlConnectionStringBuilder(configured) { Database = name };
        await ExecuteAsync(admin, $"CREATE DATABASE \"{name}\"");
        return new PostgreSqlTestDatabase(admin, name, target.ConnectionString);
    }

    public async ValueTask DisposeAsync()
    {
        // Only this database's pool is cleared: other tests keep their own connections.
        using (var connection = new NpgsqlConnection(ConnectionString))
            NpgsqlConnection.ClearPool(connection);

        await ExecuteAsync(_admin, $"DROP DATABASE IF EXISTS \"{_name}\" WITH (FORCE)");
    }

    private static async Task ExecuteAsync(NpgsqlConnectionStringBuilder connection, string sql)
    {
        await using var admin = new NpgsqlConnection(connection.ConnectionString);
        await admin.OpenAsync();
        await using var command = new NpgsqlCommand(sql, admin);
        await command.ExecuteNonQueryAsync();
    }
}
