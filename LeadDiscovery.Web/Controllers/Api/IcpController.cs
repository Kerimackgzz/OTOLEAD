using LeadDiscovery.Application.Icp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Web.Controllers.Api;

[ApiController]
[Authorize]
[Route("api/v1/campaigns/{campaignId:guid}/icp")]
public sealed class IcpController(IIcpService service) : ControllerBase
{
    [HttpPost("propose")]
    public async Task<IActionResult> Propose(
        Guid campaignId,
        IcpProposeRequest request,
        CancellationToken cancellationToken)
    {
        var response = await service.ProposeAsync(campaignId, request, cancellationToken);
        return Accepted(
            Url.Action(nameof(GetProposal), new { campaignId, proposalId = response.ProposalId }),
            response);
    }

    [HttpGet]
    public Task<CurrentIcpResponse> GetCurrent(Guid campaignId, CancellationToken cancellationToken) =>
        service.GetCurrentAsync(campaignId, cancellationToken);

    [HttpGet("proposals/{proposalId:guid}")]
    public Task<IcpProposalResponse> GetProposal(
        Guid campaignId,
        Guid proposalId,
        CancellationToken cancellationToken) =>
        service.GetProposalAsync(campaignId, proposalId, cancellationToken);

    [HttpPut("approve")]
    public Task<ApprovedIcpResponse> Approve(
        Guid campaignId,
        IcpApproveRequest request,
        CancellationToken cancellationToken) =>
        service.ApproveAsync(campaignId, request, cancellationToken);
}
