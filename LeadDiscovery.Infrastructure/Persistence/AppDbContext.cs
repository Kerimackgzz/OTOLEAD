using LeadDiscovery.Application.Abstractions.Persistence;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Domain.Icp;
using LeadDiscovery.Domain.Leads;
using LeadDiscovery.Domain.Products;
using LeadDiscovery.Domain.Research;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LeadDiscovery.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), IUnitOfWork
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<IcpProposal> IcpProposals => Set<IcpProposal>();
    public DbSet<IcpApproval> IcpApprovals => Set<IcpApproval>();
    public DbSet<ResearchJob> ResearchJobs => Set<ResearchJob>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<LeadSignal> LeadSignals => Set<LeadSignal>();
    public DbSet<CampaignLead> CampaignLeads => Set<CampaignLead>();
    public DbSet<LeadAnalysis> LeadAnalyses => Set<LeadAnalysis>();
    public DbSet<UsageEntry> UsageEntries => Set<UsageEntry>();

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new PersistenceConflictException();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        })
        {
            throw new PersistenceConflictException();
        }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
