using LeadDiscovery.Application.Icp;
using LeadDiscovery.Domain.Icp;
using Microsoft.EntityFrameworkCore;

namespace LeadDiscovery.Infrastructure.Persistence.Repositories;

public sealed class IcpRepository(AppDbContext dbContext) : IIcpRepository
{
    public Task<IcpProposal?> GetCurrentAsync(
        Guid ownerUserId,
        Guid campaignId,
        CancellationToken cancellationToken) =>
        dbContext.IcpProposals
            .Include(proposal => proposal.Approval)
            .Where(proposal => proposal.OwnerUserId == ownerUserId && proposal.CampaignId == campaignId)
            .OrderByDescending(proposal => proposal.Revision)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<IcpProposal?> GetAsync(
        Guid ownerUserId,
        Guid campaignId,
        Guid proposalId,
        CancellationToken cancellationToken) =>
        dbContext.IcpProposals
            .Include(proposal => proposal.Approval)
            .SingleOrDefaultAsync(
                proposal => proposal.Id == proposalId
                    && proposal.OwnerUserId == ownerUserId
                    && proposal.CampaignId == campaignId,
                cancellationToken);

    public async Task<int> GetNextRevisionAsync(
        Guid ownerUserId,
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var proposals = await dbContext.IcpProposals
            .Where(proposal => proposal.OwnerUserId == ownerUserId && proposal.CampaignId == campaignId)
            .MaxAsync(proposal => (int?)proposal.Revision, cancellationToken) ?? 0;
        var approvals = await dbContext.IcpApprovals
            .Where(approval => approval.OwnerUserId == ownerUserId && approval.CampaignId == campaignId)
            .MaxAsync(approval => (int?)approval.Revision, cancellationToken) ?? 0;
        return Math.Max(proposals, approvals) + 1;
    }

    public void Add(IcpProposal proposal) => dbContext.IcpProposals.Add(proposal);
    public void AddApproval(IcpApproval approval) => dbContext.IcpApprovals.Add(approval);
}
