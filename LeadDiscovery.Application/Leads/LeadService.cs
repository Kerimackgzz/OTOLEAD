using System.Text.Json;
using System.Text.Json.Serialization;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Abstractions.Authentication;
using LeadDiscovery.Application.Abstractions.Persistence;
using LeadDiscovery.Application.Campaigns;
using LeadDiscovery.Application.Common;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Application.Icp;
using LeadDiscovery.Domain.Leads;

namespace LeadDiscovery.Application.Leads;

public sealed class LeadService(
    ICurrentUser currentUser,
    ICampaignRepository campaignRepository,
    IIcpRepository icpRepository,
    ILeadRepository repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ILeadService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<CampaignLeadPage> ListAsync(
        Guid campaignId,
        CampaignLeadFilter filter,
        CancellationToken cancellationToken)
    {
        await RequireCampaignAsync(campaignId, cancellationToken);
        ValidateFilter(filter);
        var all = await repository.ListCampaignLeadsAsync(currentUser.UserId, campaignId, cancellationToken);
        var facets = new LeadFacetsResponse(
            Facets(all, item => item.Lead.SourceType),
            Facets(all, item => item.Lead.Industry),
            Facets(all, item => item.Lead.Location));

        IEnumerable<CampaignLead> query = all;
        if (filter.MinScore is not null)
            query = query.Where(item => item.Analysis?.TotalScore >= filter.MinScore);
        if (filter.MaxScore is not null)
            query = query.Where(item => item.Analysis?.TotalScore <= filter.MaxScore);
        if (filter.Categories.Count > 0)
            query = query.Where(item => item.Analysis?.Category is not null
                && filter.Categories.Any(value => value.ToString() == item.Analysis.Category));
        if (filter.Platforms.Count > 0)
            query = query.Where(item => filter.Platforms.Any(value => value.ToString() == item.Lead.SourceType));
        if (filter.Industries.Count > 0)
            query = query.Where(item => item.Lead.Industry is not null
                && filter.Industries.Contains(item.Lead.Industry, StringComparer.OrdinalIgnoreCase));
        if (filter.Locations.Count > 0)
            query = query.Where(item => item.Lead.Location is not null
                && filter.Locations.Contains(item.Lead.Location, StringComparer.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim();
            query = query.Where(item => new[] { item.Lead.DisplayName, item.Lead.CompanyName, item.Lead.JobTitle }
                .Any(value => value?.Contains(term, StringComparison.OrdinalIgnoreCase) == true));
        }
        if (filter.PrefilterDecision is not null)
            query = query.Where(item => item.PrefilterDecision == filter.PrefilterDecision.ToString());

        // Every ordering ends with the lead id so pages are deterministic even for equal keys.
        query = filter.Sort switch
        {
            "score_asc" => query
                .OrderBy(item => item.Analysis?.TotalScore is null)
                .ThenBy(item => item.Analysis?.TotalScore)
                .ThenBy(item => item.LeadId),
            "date_desc" => query
                .OrderByDescending(item => item.Lead.CollectedAt)
                .ThenBy(item => item.LeadId),
            "name_asc" => query
                .OrderBy(item => item.Lead.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.LeadId),
            _ => query
                .OrderBy(item => item.Analysis?.TotalScore is null)
                .ThenByDescending(item => item.Analysis?.TotalScore)
                .ThenBy(item => item.LeadId)
        };
        var filtered = query.ToArray();
        var items = filtered
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(MapList)
            .ToArray();
        return new CampaignLeadPage(items, filter.Page, filter.PageSize, filtered.LongLength, facets);
    }

    public async Task<CampaignLeadDetailResponse> GetAsync(
        Guid campaignId,
        Guid leadId,
        CancellationToken cancellationToken)
    {
        await RequireCampaignAsync(campaignId, cancellationToken);
        return MapDetail(await repository.GetCampaignLeadAsync(
            currentUser.UserId,
            campaignId,
            leadId,
            cancellationToken) ?? throw new ResourceNotFoundException());
    }

    public async Task<CampaignLeadDetailResponse> PersistAsync(
        LeadIngestionRequest request,
        CancellationToken cancellationToken)
    {
        var campaign = await RequireCampaignAsync(request.CampaignId, cancellationToken);
        ValidateCandidate(request.Candidate);
        // Score first: an invalid analysis must fail before anything is attached to the unit of work.
        var score = request.Analysis is null
            ? null
            : LeadScoreCalculator.Calculate(campaign.Product.SalesModel, request.Analysis.Analysis);
        var sourceKey = request.Candidate.SourceKey;
        var lead = await repository.FindBySourceKeyAsync(currentUser.UserId, sourceKey, cancellationToken);
        if (lead is null)
        {
            lead = new Lead
            {
                Id = Guid.NewGuid(),
                OwnerUserId = currentUser.UserId,
                SourceType = request.Candidate.SourceType.ToString(),
                SourceExternalId = request.Candidate.SourceExternalId,
                SourceKey = sourceKey
            };
            repository.Add(lead);
        }
        foreach (var signal in ApplyCandidate(lead, request.Candidate))
            repository.Add(signal);

        var campaignLead = await repository.GetCampaignLeadAsync(
            currentUser.UserId,
            request.CampaignId,
            lead.Id,
            cancellationToken);
        if (campaignLead is null)
        {
            campaignLead = new CampaignLead
            {
                OwnerUserId = currentUser.UserId,
                CampaignId = request.CampaignId,
                LeadId = lead.Id,
                Lead = lead,
                CreatedAt = timeProvider.GetUtcNow()
            };
            repository.Add(campaignLead);
        }

        var currentIcp = await icpRepository.GetCurrentAsync(currentUser.UserId, request.CampaignId, cancellationToken);
        var prefilter = LeadPrefilter.Evaluate(currentIcp?.Approval, request.Candidate);
        campaignLead.PrefilterDecision = prefilter.Decision.ToString();
        campaignLead.ReviewReason = prefilter.ReviewReason;

        if (request.Analysis is not null && score is not null)
        {
            var analysis = campaignLead.Analysis ?? new LeadAnalysis
            {
                Id = Guid.NewGuid(),
                OwnerUserId = currentUser.UserId,
                CampaignId = request.CampaignId,
                LeadId = lead.Id,
                CampaignLead = campaignLead
            };
            ApplyAnalysis(analysis, request.Analysis, score);
            if (campaignLead.Analysis is null)
            {
                campaignLead.Analysis = analysis;
                repository.Add(analysis);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return MapDetail(campaignLead);
    }

    private async Task<Domain.Campaigns.Campaign> RequireCampaignAsync(
        Guid campaignId,
        CancellationToken cancellationToken) =>
        await campaignRepository.GetAsync(currentUser.UserId, campaignId, cancellationToken)
        ?? throw new ResourceNotFoundException();

    private static void ValidateCandidate(SourceCandidate candidate)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(candidate.SourceExternalId))
            errors["candidate"] = ["candidate source identity is required."];
        if (string.IsNullOrWhiteSpace(candidate.DisplayName))
            errors["candidate.displayName"] = ["candidate.displayName is required."];
        if (candidate.CollectedAt == default || candidate.CollectedAt.Offset != TimeSpan.Zero)
            errors["candidate.collectedAt"] = ["candidate.collectedAt must be UTC."];
        if (!Enum.IsDefined(candidate.SourceType))
            errors["candidate.sourceType"] = ["candidate.sourceType is invalid."];
        if (!SafeHttpUrl.IsValidOrNull(candidate.SourceUrl)
            || candidate.PublicSignals.Any(signal => !SafeHttpUrl.IsValidOrNull(signal.SourceUrl)))
        {
            errors["candidate.sourceUrl"] = ["candidate URLs must be absolute http or https URLs."];
        }
        if (errors.Count > 0)
            throw new RequestValidationException(errors);
    }

    // Returns the new signals: they are attached explicitly because EF treats graph-discovered entities that
    // already carry a key as existing rows.
    private static List<LeadSignal> ApplyCandidate(Lead lead, SourceCandidate candidate)
    {
        lead.SourceUrl = candidate.SourceUrl;
        lead.DisplayName = candidate.DisplayName.Trim();
        lead.CompanyName = Trim(candidate.CompanyName);
        lead.JobTitle = Trim(candidate.JobTitle);
        lead.Location = Trim(candidate.Location);
        lead.Industry = Trim(candidate.Industry);
        lead.CompanySizeBand = Trim(candidate.CompanySizeBand);
        lead.CollectedAt = candidate.CollectedAt;
        lead.IsMock = candidate.IsMock;
        lead.Signals.Clear();
        var signals = candidate.PublicSignals.Select(signal => new LeadSignal
        {
            Id = Guid.NewGuid(),
            LeadId = lead.Id,
            Lead = lead,
            Kind = signal.Kind.ToString(),
            Text = signal.Text,
            SourceUrl = signal.SourceUrl,
            ObservedAt = signal.ObservedAt
        }).ToList();
        lead.Signals.AddRange(signals);
        return signals;
    }

    private static void ApplyAnalysis(LeadAnalysis entity, LeadAnalysisResult result, LeadScoreResponse score)
    {
        entity.MetricsJson = JsonSerializer.Serialize(result.Analysis.Metrics, JsonOptions);
        entity.NeedSignalsJson = JsonSerializer.Serialize(result.Analysis.NeedSignals, JsonOptions);
        entity.EvidenceJson = JsonSerializer.Serialize(result.Analysis.Evidence, JsonOptions);
        entity.UncertaintiesJson = JsonSerializer.Serialize(result.Analysis.Uncertainties, JsonOptions);
        entity.WhyFitJson = JsonSerializer.Serialize(result.Analysis.WhyFit, JsonOptions);
        entity.WhyNotHigherJson = JsonSerializer.Serialize(result.Analysis.WhyNotHigher, JsonOptions);
        entity.MissingDataJson = JsonSerializer.Serialize(result.Analysis.MissingData, JsonOptions);
        entity.Summary = result.Analysis.Summary;
        entity.Provider = result.Provenance.Provider;
        entity.Model = result.Provenance.Model;
        entity.PromptVersion = result.Provenance.PromptVersion;
        entity.AnalysedAt = result.Provenance.AnalysedAt;
        entity.IsMock = result.Provenance.IsMock;
        entity.TotalScore = score.TotalScore;
        entity.Category = score.Category?.ToString();
        entity.Confidence = score.Confidence;
        entity.BreakdownJson = JsonSerializer.Serialize(score.Breakdown, JsonOptions);
        entity.WeightVersion = score.WeightVersion;
    }

    private static LeadListItemResponse MapList(CampaignLead item)
    {
        var analysis = item.Analysis is null ? null : Analysis(item.Analysis);
        var purchaseIntent = analysis?.Metrics.FirstOrDefault(metric => metric.Criterion == AnalysisCriterion.PurchaseIntent)?.Value;
        return new LeadListItemResponse(
            item.LeadId,
            Candidate(item.Lead),
            item.Analysis is null ? null : new LeadScoreSummary(
                item.Analysis.TotalScore,
                item.Analysis.Category is null ? null : Enum.Parse<LeadCategory>(item.Analysis.Category),
                item.Analysis.Confidence),
            analysis is { NeedSignals.Count: > 0 } ? analysis.NeedSignals[0].Summary : null,
            analysis?.Summary,
            purchaseIntent switch { >= 70 => IntentLevel.High, >= 40 => IntentLevel.Medium, not null => IntentLevel.Low, _ => IntentLevel.Unknown },
            Enum.Parse<PrefilterDecision>(item.PrefilterDecision),
            item.ReviewReason);
    }

    private static CampaignLeadDetailResponse MapDetail(CampaignLead item) => new(
        item.CampaignId,
        Candidate(item.Lead),
        new PrefilterResponse(Enum.Parse<PrefilterDecision>(item.PrefilterDecision), item.ReviewReason),
        item.Analysis is null ? null : Analysis(item.Analysis),
        item.Analysis is null ? null : new LeadScoreResponse(
            item.Analysis.TotalScore,
            item.Analysis.Category is null ? null : Enum.Parse<LeadCategory>(item.Analysis.Category),
            item.Analysis.Confidence,
            Deserialize<ScoreBreakdownResponse>(item.Analysis.BreakdownJson),
            item.Analysis.WeightVersion));

    private static CandidateResponse Candidate(Lead lead) => new(
        lead.Id,
        Enum.Parse<SourceType>(lead.SourceType),
        lead.SourceUrl,
        lead.DisplayName,
        lead.CompanyName,
        lead.JobTitle,
        lead.Location,
        lead.Industry,
        lead.CompanySizeBand,
        lead.Signals.Select(signal => signal.Text).ToArray(),
        lead.CollectedAt,
        lead.IsMock);

    private static LeadAnalysisResponse Analysis(LeadAnalysis analysis) => new(
        Deserialize<AnalysisMetric>(analysis.MetricsJson),
        Deserialize<AnalysisNeedSignal>(analysis.NeedSignalsJson),
        Deserialize<AnalysisEvidence>(analysis.EvidenceJson),
        Deserialize<string>(analysis.UncertaintiesJson),
        Deserialize<string>(analysis.WhyFitJson),
        Deserialize<string>(analysis.WhyNotHigherJson),
        Deserialize<string>(analysis.MissingDataJson),
        analysis.Summary,
        analysis.Provider,
        analysis.Model,
        analysis.PromptVersion,
        analysis.AnalysedAt,
        analysis.IsMock);

    private static T[] Deserialize<T>(string json) => JsonSerializer.Deserialize<T[]>(json, JsonOptions) ?? [];
    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static FacetValueResponse[] Facets(
        IEnumerable<CampaignLead> items,
        Func<CampaignLead, string?> selector) => items
        .Select(selector)
        .Where(value => !string.IsNullOrWhiteSpace(value))
        .GroupBy(value => value!, StringComparer.OrdinalIgnoreCase)
        .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
        .Select(group => new FacetValueResponse(group.First()!, group.LongCount()))
        .ToArray();

    private static void ValidateFilter(CampaignLeadFilter filter)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (filter.Page < 1)
            errors["page"] = ["page must be greater than or equal to 1."];
        if (filter.PageSize is < 1 or > 100)
            errors["pageSize"] = ["pageSize must be between 1 and 100."];
        if (filter.MinScore is < 0 or > 100)
            errors["minScore"] = ["minScore must be between 0 and 100."];
        if (filter.MaxScore is < 0 or > 100)
            errors["maxScore"] = ["maxScore must be between 0 and 100."];
        if (filter.MinScore is not null && filter.MaxScore < filter.MinScore)
            errors["maxScore"] = ["maxScore must be greater than or equal to minScore."];
        if (filter.Query?.Trim().Length > 200)
            errors["q"] = ["q must contain at most 200 characters."];
        if (filter.Sort is not ("score_desc" or "score_asc" or "date_desc" or "name_asc"))
            errors["sort"] = ["sort is invalid."];
        if (filter.Categories.Any(value => !Enum.IsDefined(value)))
            errors["category"] = ["category contains an invalid value."];
        if (filter.Platforms.Any(value => !Enum.IsDefined(value)))
            errors["platform"] = ["platform contains an invalid value."];
        if (filter.PrefilterDecision is not null && !Enum.IsDefined(filter.PrefilterDecision.Value))
            errors["prefilterDecision"] = ["prefilterDecision is invalid."];
        if (errors.Count > 0)
            throw new RequestValidationException(errors);
    }
}
