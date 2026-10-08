using LeadDiscovery.Application.Campaigns;
using LeadDiscovery.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Web.Controllers.Api;

[ApiController]
[Authorize]
[Route("api/v1/campaigns")]
public sealed class CampaignsController(ICampaignService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResponse<CampaignResponse>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        service.ListAsync(page, pageSize, cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<CampaignResponse> Get(Guid id, CancellationToken cancellationToken) =>
        service.GetAsync(id, cancellationToken);

    [HttpPost]
    public async Task<ActionResult<CampaignResponse>> Create(
        CampaignCreateRequest request,
        CancellationToken cancellationToken)
    {
        var response = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = response.Id }, response);
    }

    [HttpPut("{id:guid}")]
    public Task<CampaignResponse> Update(
        Guid id,
        CampaignUpdateRequest request,
        CancellationToken cancellationToken) =>
        service.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
