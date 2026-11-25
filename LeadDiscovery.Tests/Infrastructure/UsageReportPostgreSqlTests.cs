using LeadDiscovery.Application.Usage;
using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Domain.Products;
using LeadDiscovery.Domain.Research;
using LeadDiscovery.Infrastructure.Persistence;
using LeadDiscovery.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Tests.Infrastructure;

/// <summary>
/// Maliyet kayıtları gerçek PostgreSQL'de: kayıt, iş/kampanya/genel toplam ve kullanıcı yalıtımı. Bağlantı dizesi yoksa
/// (<c>ConnectionStrings__DefaultConnection</c>) diğer PostgreSQL testleri gibi erken döner.
/// </summary>
public sealed class UsageReportPostgreSqlTests
{
    [Fact]
    public async Task RecordedCallsAreSummedPerJobCampaignAndOverallForTheirOwnerOnly()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();
        if (database is null)
            return;

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).Options;
        await using (var migrator = new AppDbContext(options))
            await migrator.Database.MigrateAsync(CancellationToken.None);

        var owner = Guid.NewGuid();
        var stranger = Guid.NewGuid();
        var (campaignId, jobA, jobB) = await SeedAsync(options, owner, stranger);

        var services = new ServiceCollection();
        services.AddSingleton(options);
        services.AddScoped(provider => new AppDbContext(provider.GetRequiredService<DbContextOptions<AppDbContext>>()));
        await using var provider = services.BuildServiceProvider();
        var recorder = new DbUsageRecorder(provider.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System);

        // No scope: nothing is stored.
        await recorder.RecordAsync(Llm(100, 50, 0.5m), CancellationToken.None);

        using (UsageContext.Begin(new UsageScope(owner, campaignId, jobA)))
        {
            await recorder.RecordAsync(Llm(1000, 400, 0.0004m), CancellationToken.None);
            await recorder.RecordAsync(Llm(2000, 600, 0.0006m), CancellationToken.None);
            await recorder.RecordAsync(Search(0.001m), CancellationToken.None);
        }

        using (UsageContext.Begin(new UsageScope(owner, campaignId, jobB)))
            await recorder.RecordAsync(Llm(500, 100, 0.0002m), CancellationToken.None);

        // ICP suggestion: campaign level, no job.
        using (UsageContext.Begin(new UsageScope(owner, campaignId, null)))
            await recorder.RecordAsync(Llm(300, 200, 0.0001m), CancellationToken.None);

        await using var db = new AppDbContext(options);
        var repository = new UsageReportRepository(db);
        var todayStart = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        var report = await repository.GetReportAsync(owner, todayStart, 50, CancellationToken.None);

        Assert.Equal(4, report.Overall.LlmCalls);
        Assert.Equal(1, report.Overall.SearchQueries);
        Assert.Equal(3800, report.Overall.InputTokens);
        Assert.Equal(1300, report.Overall.OutputTokens);
        Assert.Equal(0.0023m, report.Overall.CostUsd);
        Assert.Equal(report.Overall.CostUsd, report.Today.CostUsd);

        var campaign = Assert.Single(report.Campaigns);
        Assert.Equal("UK card users", campaign.CampaignName);
        Assert.Equal(0.0023m, campaign.Totals.CostUsd);

        var first = report.Jobs.Single(job => job.JobId == jobA);
        Assert.Equal(2, first.Totals.LlmCalls);
        Assert.Equal(1, first.Totals.SearchQueries);
        Assert.Equal(3000, first.Totals.InputTokens);
        Assert.Equal(0.002m, first.Totals.CostUsd);
        Assert.Equal(0.0002m, report.Jobs.Single(job => job.JobId == jobB).Totals.CostUsd);

        var other = await repository.GetReportAsync(stranger, todayStart, 50, CancellationToken.None);
        Assert.Equal(UsageTotals.Empty, other.Overall);
        Assert.Empty(other.Campaigns);
        Assert.Empty(other.Jobs);
    }

    private static UsageRecord Llm(int input, int output, decimal cost) =>
        new(UsageKind.Llm, "lead.analyze.batch", "openai", "gpt-4o-mini", input, output, cost, false);

    private static UsageRecord Search(decimal cost) =>
        new(UsageKind.Search, "search.LinkedIn", "serper", null, 0, 0, cost, false);

    private static async Task<(Guid CampaignId, Guid JobA, Guid JobB)> SeedAsync(
        DbContextOptions<AppDbContext> options,
        Guid owner,
        Guid stranger)
    {
        var now = DateTimeOffset.UtcNow;
        var productId = Guid.NewGuid();
        var campaignId = Guid.NewGuid();
        var jobA = Guid.NewGuid();
        var jobB = Guid.NewGuid();
        await using var db = new AppDbContext(options);
        db.Users.AddRange(
            new ApplicationUser { Id = owner, UserName = $"owner-{owner:N}" },
            new ApplicationUser { Id = stranger, UserName = $"owner-{stranger:N}" });
        db.Products.Add(new Product
        {
            Id = productId,
            OwnerUserId = owner,
            Name = "Virtual cards",
            Description = "Travel-friendly virtual cards",
            SalesModel = SalesModel.B2C,
            CreatedAt = now,
            UpdatedAt = now
        });
        db.Campaigns.Add(new Campaign
        {
            Id = campaignId,
            ProductId = productId,
            OwnerUserId = owner,
            Name = "UK card users",
            Status = CampaignStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        });
        db.ResearchJobs.AddRange(
            new ResearchJob { Id = jobA, OwnerUserId = owner, CampaignId = campaignId, Sources = ["Mock"], Status = "Completed", CreatedAt = now },
            new ResearchJob { Id = jobB, OwnerUserId = owner, CampaignId = campaignId, Sources = ["Mock"], Status = "Completed", CreatedAt = now.AddMinutes(1) });
        await db.SaveChangesAsync(CancellationToken.None);
        return (campaignId, jobA, jobB);
    }
}
