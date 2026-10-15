using LeadDiscovery.Application.Research;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Web.Controllers.Api;

[ApiController]
[Authorize]
[Route("api/v1/campaigns/{campaignId:guid}/research-jobs")]
public sealed class ResearchJobsController(IResearchJobService service) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Start(
        Guid campaignId,
        ResearchJobStartRequest request,
        CancellationToken cancellationToken)
    {
        var response = await service.StartAsync(campaignId, request, cancellationToken);
        return Accepted(Url.Action(nameof(Get), new { campaignId, jobId = response.Id }), response);
    }

    [HttpGet("{jobId:guid}")]
    public Task<ResearchJobResponse> Get(Guid campaignId, Guid jobId, CancellationToken cancellationToken) =>
        service.GetAsync(campaignId, jobId, cancellationToken);
}
