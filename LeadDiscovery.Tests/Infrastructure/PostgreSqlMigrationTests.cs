using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Domain.Products;
using LeadDiscovery.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LeadDiscovery.Tests.Infrastructure;

public sealed class PostgreSqlMigrationTests
{
    [Fact]
    public async Task ProductCampaignMigrationAppliesToCiPostgreSql()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            return;

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        await using var dbContext = new AppDbContext(options);

        await dbContext.Database.MigrateAsync(CancellationToken.None);
        var appliedMigrations = await dbContext.Database.GetAppliedMigrationsAsync(
            CancellationToken.None);

        Assert.Contains(appliedMigrations, migration => migration.EndsWith("_ProductCampaign", StringComparison.Ordinal));
        _ = await dbContext.Products.CountAsync(CancellationToken.None);
        _ = await dbContext.Campaigns.CountAsync(CancellationToken.None);

        var ownerId = Guid.NewGuid();
        var otherOwnerId = Guid.NewGuid();
        dbContext.Users.AddRange(
            new ApplicationUser { Id = ownerId, UserName = $"owner-{ownerId:N}" },
            new ApplicationUser { Id = otherOwnerId, UserName = $"owner-{otherOwnerId:N}" });
        var now = DateTimeOffset.UtcNow;
        var product = new Product
        {
            Id = Guid.NewGuid(),
            OwnerUserId = ownerId,
            Name = "Tenant-owned product",
            Description = "PostgreSQL constraint fixture",
            SalesModel = SalesModel.B2B,
            CreatedAt = now,
            UpdatedAt = now
        };
        dbContext.Products.Add(product);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        dbContext.Campaigns.Add(new Campaign
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            OwnerUserId = otherOwnerId,
            Name = "Cross-tenant attempt",
            Status = CampaignStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        });

        await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
    }
}
