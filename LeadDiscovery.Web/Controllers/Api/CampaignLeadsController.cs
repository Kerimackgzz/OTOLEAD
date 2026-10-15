using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Leads;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LeadDiscovery.Web.Controllers.Api;

[ApiController]
[Authorize]
[Route("api/v1/campaigns/{campaignId:guid}/leads")]
public sealed class CampaignLeadsController(ILeadService service) : ControllerBase
{
    [HttpGet]
    public Task<CampaignLeadPage> List(
        Guid campaignId,
        [FromQuery] CampaignLeadQuery query,
        CancellationToken cancellationToken) =>
        service.ListAsync(campaignId, query.ToFilter(), cancellationToken);

    [HttpGet("{leadId:guid}")]
    public Task<CampaignLeadDetailResponse> Get(
        Guid campaignId,
        Guid leadId,
        CancellationToken cancellationToken) =>
        service.GetAsync(campaignId, leadId, cancellationToken);
}

/// <summary>Query-string binding model for the campaign lead list (v1 section 10). Repeated keys are arrays.</summary>
public sealed class CampaignLeadQuery
{
    public int? MinScore { get; init; }
    public int? MaxScore { get; init; }

    [FromQuery(Name = "category")]
    public LeadCategory[] Category { get; init; } = [];

    [FromQuery(Name = "platform")]
    public SourceType[] Platform { get; init; } = [];

    [FromQuery(Name = "industry")]
    public string[] Industry { get; init; } = [];

    [FromQuery(Name = "location")]
    public string[] Location { get; init; } = [];

    [FromQuery(Name = "q")]
    public string? Query { get; init; }

    public PrefilterDecision? PrefilterDecision { get; init; }
    public string Sort { get; init; } = "score_desc";
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;

    public CampaignLeadFilter ToFilter() => new(
        MinScore,
        MaxScore,
        Category,
        Platform,
        Industry,
        Location,
        Query,
        PrefilterDecision,
        Sort,
        Page,
        PageSize);
}
