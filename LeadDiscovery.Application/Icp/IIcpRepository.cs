using LeadDiscovery.Domain.Icp;

namespace LeadDiscovery.Application.Icp;

public interface IIcpRepository
{
    /// <summary>The current proposal is the one with the highest revision.</summary>
    Task<IcpProposal?> GetCurrentAsync(Guid ownerUserId, Guid campaignId, CancellationToken cancellationToken);
    Task<IcpProposal?> GetAsync(Guid ownerUserId, Guid campaignId, Guid proposalId, CancellationToken cancellationToken);
    Task<int> GetNextRevisionAsync(Guid ownerUserId, Guid campaignId, CancellationToken cancellationToken);
    void Add(IcpProposal proposal);
    void AddApproval(IcpApproval approval);
}

public interface IIcpService
{
    Task<IcpProposalResponse> ProposeAsync(Guid campaignId, IcpProposeRequest request, CancellationToken cancellationToken);
    Task<CurrentIcpResponse> GetCurrentAsync(Guid campaignId, CancellationToken cancellationToken);
    Task<IcpProposalResponse> GetProposalAsync(Guid campaignId, Guid proposalId, CancellationToken cancellationToken);
    Task<ApprovedIcpResponse> ApproveAsync(Guid campaignId, IcpApproveRequest request, CancellationToken cancellationToken);
}
