using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Icp;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Abstractions.Authentication;
using LeadDiscovery.Application.Abstractions.Persistence;
using LeadDiscovery.Application.Campaigns;
using LeadDiscovery.Application.Common;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Application.Usage;
using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Domain.Icp;

namespace LeadDiscovery.Application.Icp;

public sealed class IcpService(
    ICurrentUser currentUser,
    ICampaignRepository campaignRepository,
    IIcpRepository repository,
    IIcpSuggestionService suggestions,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IIcpService
{
    private const int MaxItems = 100;
    private const int MaxItemLength = 200;
    private const int MaxReasoningLength = 4000;

    public async Task<IcpProposalResponse> ProposeAsync(
        Guid campaignId,
        IcpProposeRequest request,
        CancellationToken cancellationToken)
    {
        var campaign = await RequireCampaignAsync(campaignId, cancellationToken);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (request.Mode is null || !Enum.IsDefined(request.Mode.Value))
            errors["mode"] = ["mode is required and must be Manual or Ai."];
        if (request.AdditionalContext?.Trim().Length > 2000)
            errors["additionalContext"] = ["additionalContext must contain at most 2000 characters."];
        if (errors.Count > 0)
            throw new RequestValidationException(errors);

        var proposal = new IcpProposal
        {
            Id = Guid.NewGuid(),
            OwnerUserId = currentUser.UserId,
            CampaignId = campaignId,
            ProposalVersion = Token("pv"),
            Mode = request.Mode!.Value.ToString(),
            ReasoningSummary = "Manual ICP proposal.",
            IsMock = false,
            CreatedAt = timeProvider.GetUtcNow()
        };
        if (request.Mode == IcpProposalMode.Ai)
            await ApplySuggestionAsync(proposal, campaign, request.AdditionalContext, cancellationToken);
        proposal.Revision = await repository.GetNextRevisionAsync(currentUser.UserId, campaignId, cancellationToken);
        repository.Add(proposal);
        await SaveOrConflictAsync(cancellationToken);
        return MapProposal(proposal);
    }

    public async Task<CurrentIcpResponse> GetCurrentAsync(Guid campaignId, CancellationToken cancellationToken)
    {
        await RequireCampaignAsync(campaignId, cancellationToken);
        var proposal = await repository.GetCurrentAsync(currentUser.UserId, campaignId, cancellationToken)
            ?? throw new ResourceNotFoundException();
        return MapCurrent(proposal);
    }

    public async Task<IcpProposalResponse> GetProposalAsync(
        Guid campaignId,
        Guid proposalId,
        CancellationToken cancellationToken)
    {
        await RequireCampaignAsync(campaignId, cancellationToken);
        return MapProposal(await repository.GetAsync(currentUser.UserId, campaignId, proposalId, cancellationToken)
            ?? throw new ResourceNotFoundException());
    }

    public async Task<ApprovedIcpResponse> ApproveAsync(
        Guid campaignId,
        IcpApproveRequest request,
        CancellationToken cancellationToken)
    {
        await RequireCampaignAsync(campaignId, cancellationToken);
        var profile = ValidateAndNormalize(request.Profile);
        if (request.ProposalId == Guid.Empty)
            throw Validation("proposalId", "proposalId is required.");
        if (string.IsNullOrWhiteSpace(request.ProposalVersion))
            throw Validation("proposalVersion", "proposalVersion is required.");

        var proposal = await repository.GetAsync(
            currentUser.UserId,
            campaignId,
            request.ProposalId,
            cancellationToken) ?? throw new ResourceNotFoundException();
        var current = await repository.GetCurrentAsync(currentUser.UserId, campaignId, cancellationToken);
        if (current?.Id != proposal.Id
            || !string.Equals(proposal.ProposalVersion, request.ProposalVersion, StringComparison.Ordinal))
        {
            throw new IcpVersionConflictException();
        }

        // Editing an approved ICP: the current proposal already carries an approval, so the edit becomes a new
        // revision of the same proposal (suggestion, provenance and isMock kept) in the same unit of work. The old
        // proposal is superseded, so a second tab still holding it gets the 409 above.
        if (proposal.Approval is not null)
            proposal = await ReviseAsync(proposal, cancellationToken);

        var approval = new IcpApproval
        {
            Id = Guid.NewGuid(),
            OwnerUserId = currentUser.UserId,
            CampaignId = campaignId,
            ProposalId = proposal.Id,
            ProfileVersion = Token("iv"),
            Revision = proposal.Revision + 1,
            Segments = profile.Segments!.ToArray(),
            Countries = profile.Countries!.ToArray(),
            Industries = profile.Industries!.ToArray(),
            SubIndustries = profile.SubIndustries!.ToArray(),
            CompanySizes = profile.CompanySizes!.ToArray(),
            JobTitles = profile.JobTitles!.ToArray(),
            Interests = profile.Interests!.ToArray(),
            PositiveKeywords = profile.PositiveKeywords!.ToArray(),
            NegativeKeywords = profile.NegativeKeywords!.ToArray(),
            PlatformSuggestions = profile.PlatformSuggestions!.Select(value => value.ToString()).ToArray(),
            NeedSignals = profile.NeedSignals!.ToArray(),
            IsMock = proposal.IsMock,
            ApprovedAt = timeProvider.GetUtcNow(),
            Proposal = proposal
        };
        proposal.Approval = approval;
        repository.AddApproval(approval);
        await SaveOrConflictAsync(cancellationToken);
        return MapApproval(proposal, approval);
    }

    private async Task SaveOrConflictAsync(CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            throw new IcpVersionConflictException();
        }
    }

    private async Task<Campaign> RequireCampaignAsync(Guid campaignId, CancellationToken cancellationToken) =>
        await campaignRepository.GetAsync(currentUser.UserId, campaignId, cancellationToken)
            ?? throw new ResourceNotFoundException();

    // The suggestion service returns a draft with its own provenance (provider, model, prompt version, mock flag).
    // Any provider failure or unusable output is reported as one safe 503: internal llm_* codes, provider text and
    // validation details never reach the API.
    private async Task ApplySuggestionAsync(
        IcpProposal proposal,
        Campaign campaign,
        string? additionalContext,
        CancellationToken cancellationToken)
    {
        IcpSuggestion suggestion;
        using var usageScope = UsageContext.Begin(new UsageScope(currentUser.UserId, campaign.Id, null));
        try
        {
            suggestion = await suggestions.SuggestAsync(
                new IcpSuggestionRequest
                {
                    Product = ProductBriefMapper.ToBrief(campaign.Product),
                    AdditionalContext = string.IsNullOrWhiteSpace(additionalContext) ? null : additionalContext.Trim()
                },
                cancellationToken);
        }
        catch (LlmProviderException)
        {
            throw new ServiceUnavailableException("The ICP provider could not produce a proposal.");
        }

        var output = suggestion.Proposal;
        NormalizedIcpProfile profile;
        try
        {
            profile = ValidateAndNormalize(new NormalizedIcpProfile(
                output.Segments,
                output.Countries,
                output.Industries,
                output.SubIndustries,
                output.CompanySizes,
                output.JobTitles,
                output.Interests,
                output.PositiveKeywords,
                output.NegativeKeywords,
                output.PlatformSuggestions,
                output.NeedSignals));
        }
        catch (RequestValidationException)
        {
            throw new ServiceUnavailableException("The ICP provider returned an unusable proposal.");
        }

        proposal.Segments = profile.Segments!.ToArray();
        proposal.Countries = profile.Countries!.ToArray();
        proposal.Industries = profile.Industries!.ToArray();
        proposal.SubIndustries = profile.SubIndustries!.ToArray();
        proposal.CompanySizes = profile.CompanySizes!.ToArray();
        proposal.JobTitles = profile.JobTitles!.ToArray();
        proposal.Interests = profile.Interests!.ToArray();
        proposal.PositiveKeywords = profile.PositiveKeywords!.ToArray();
        proposal.NegativeKeywords = profile.NegativeKeywords!.ToArray();
        proposal.PlatformSuggestions = profile.PlatformSuggestions!.Select(value => value.ToString()).ToArray();
        proposal.NeedSignals = profile.NeedSignals!.ToArray();
        proposal.ReasoningSummary = Truncate(output.ReasoningSummary, MaxReasoningLength);
        proposal.Provider = suggestion.Provenance.Provider;
        proposal.Model = suggestion.Provenance.Model;
        proposal.PromptVersion = suggestion.Provenance.PromptVersion;
        proposal.IsMock = suggestion.Provenance.IsMock;
    }

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];

    private static NormalizedIcpProfile ValidateAndNormalize(NormalizedIcpProfile? profile)
    {
        if (profile is null)
            throw Validation("profile", "profile is required.");

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        Require(profile.Segments, "profile.segments", errors);
        Require(profile.Countries, "profile.countries", errors);
        Require(profile.Industries, "profile.industries", errors);
        Require(profile.SubIndustries, "profile.subIndustries", errors);
        Require(profile.CompanySizes, "profile.companySizes", errors);
        Require(profile.JobTitles, "profile.jobTitles", errors);
        Require(profile.Interests, "profile.interests", errors);
        Require(profile.PositiveKeywords, "profile.positiveKeywords", errors);
        Require(profile.NegativeKeywords, "profile.negativeKeywords", errors);
        Require(profile.PlatformSuggestions, "profile.platformSuggestions", errors);
        Require(profile.NeedSignals, "profile.needSignals", errors);
        if (profile.Countries is not null)
        {
            var invalid = profile.Countries
                .Select(value => value?.Trim().ToUpperInvariant())
                .FirstOrDefault(value => string.IsNullOrWhiteSpace(value) || !IsoCodeCatalog.IsCountry(value));
            if (invalid is not null)
                errors["profile.countries"] = ["profile.countries must contain only ISO 3166-1 alpha-2 codes."];
        }
        LimitSize(profile.Segments, "profile.segments", errors);
        LimitSize(profile.Countries, "profile.countries", errors);
        LimitSize(profile.Industries, "profile.industries", errors);
        LimitSize(profile.SubIndustries, "profile.subIndustries", errors);
        LimitSize(profile.CompanySizes, "profile.companySizes", errors);
        LimitSize(profile.JobTitles, "profile.jobTitles", errors);
        LimitSize(profile.Interests, "profile.interests", errors);
        LimitSize(profile.PositiveKeywords, "profile.positiveKeywords", errors);
        LimitSize(profile.NegativeKeywords, "profile.negativeKeywords", errors);
        LimitSize(profile.NeedSignals, "profile.needSignals", errors);
        if (profile.PlatformSuggestions?.Any(value => !Enum.IsDefined(value)) == true)
            errors["profile.platformSuggestions"] = ["profile.platformSuggestions contains an invalid source."];
        if (errors.Count > 0)
            throw new RequestValidationException(errors);

        return new NormalizedIcpProfile(
            Normalize(profile.Segments!),
            Normalize(profile.Countries!, uppercase: true),
            Normalize(profile.Industries!),
            Normalize(profile.SubIndustries!),
            Normalize(profile.CompanySizes!),
            Normalize(profile.JobTitles!),
            Normalize(profile.Interests!),
            Normalize(profile.PositiveKeywords!),
            Normalize(profile.NegativeKeywords!),
            profile.PlatformSuggestions!.Distinct().ToArray(),
            Normalize(profile.NeedSignals!));
    }

    private static void LimitSize(IReadOnlyList<string>? values, string key, Dictionary<string, string[]> errors)
    {
        if (values is null || errors.ContainsKey(key))
            return;
        if (values.Count > MaxItems || values.Any(value => value?.Trim().Length > MaxItemLength))
            errors[key] = [$"{key} accepts at most {MaxItems} items of at most {MaxItemLength} characters."];
    }

    private static void Require<T>(IReadOnlyList<T>? values, string key, Dictionary<string, string[]> errors)
    {
        if (values is null)
            errors[key] = [$"{key} is required; use an empty array for an intentional empty value."];
    }

    private static string[] Normalize(IReadOnlyList<string> values, bool uppercase = false) => values
        .Where(value => !string.IsNullOrWhiteSpace(value))
        .Select(value => uppercase ? value.Trim().ToUpperInvariant() : value.Trim())
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    private async Task<IcpProposal> ReviseAsync(IcpProposal approved, CancellationToken cancellationToken)
    {
        var revision = new IcpProposal
        {
            Id = Guid.NewGuid(),
            OwnerUserId = approved.OwnerUserId,
            CampaignId = approved.CampaignId,
            ProposalVersion = Token("pv"),
            Revision = await repository.GetNextRevisionAsync(currentUser.UserId, approved.CampaignId, cancellationToken),
            Mode = approved.Mode,
            Segments = approved.Segments,
            Countries = approved.Countries,
            Industries = approved.Industries,
            SubIndustries = approved.SubIndustries,
            CompanySizes = approved.CompanySizes,
            JobTitles = approved.JobTitles,
            Interests = approved.Interests,
            PositiveKeywords = approved.PositiveKeywords,
            NegativeKeywords = approved.NegativeKeywords,
            PlatformSuggestions = approved.PlatformSuggestions,
            NeedSignals = approved.NeedSignals,
            ReasoningSummary = approved.ReasoningSummary,
            Provider = approved.Provider,
            Model = approved.Model,
            PromptVersion = approved.PromptVersion,
            IsMock = approved.IsMock,
            CreatedAt = timeProvider.GetUtcNow()
        };
        repository.Add(revision);
        return revision;
    }

    private static string Token(string prefix) => $"{prefix}_{Guid.NewGuid():N}";
    private static RequestValidationException Validation(string key, string message) =>
        new(new Dictionary<string, string[]>(StringComparer.Ordinal) { [key] = [message] });

    private static IcpProposalResponse MapProposal(IcpProposal proposal) => new(
        proposal.Id,
        proposal.CampaignId,
        proposal.ProposalVersion,
        proposal.Revision,
        "Proposed",
        Enum.Parse<IcpProposalMode>(proposal.Mode),
        Profile(proposal),
        proposal.ReasoningSummary,
        proposal.Provider,
        proposal.Model,
        proposal.PromptVersion,
        proposal.IsMock,
        proposal.CreatedAt);

    private static ApprovedIcpResponse MapApproval(IcpProposal proposal, IcpApproval approval) => new(
        approval.CampaignId,
        proposal.Id,
        proposal.ProposalVersion,
        approval.ProfileVersion,
        approval.Revision,
        "Approved",
        Profile(approval),
        approval.IsMock,
        approval.ApprovedAt);

    private static CurrentIcpResponse MapCurrent(IcpProposal proposal)
    {
        var approval = proposal.Approval;
        return new CurrentIcpResponse(
            proposal.CampaignId,
            proposal.Id,
            proposal.ProposalVersion,
            approval?.ProfileVersion,
            approval?.Revision ?? proposal.Revision,
            approval is null ? "Proposed" : "Approved",
            Enum.Parse<IcpProposalMode>(proposal.Mode),
            approval is null ? Profile(proposal) : Profile(approval),
            proposal.ReasoningSummary,
            proposal.Provider,
            proposal.Model,
            proposal.PromptVersion,
            approval?.IsMock ?? proposal.IsMock,
            proposal.CreatedAt,
            approval?.ApprovedAt);
    }

    internal static NormalizedIcpProfile Profile(IcpProposal profile) => new(
        profile.Segments, profile.Countries, profile.Industries, profile.SubIndustries,
        profile.CompanySizes, profile.JobTitles, profile.Interests, profile.PositiveKeywords,
        profile.NegativeKeywords, ParseSources(profile.PlatformSuggestions), profile.NeedSignals);

    internal static NormalizedIcpProfile Profile(IcpApproval profile) => new(
        profile.Segments, profile.Countries, profile.Industries, profile.SubIndustries,
        profile.CompanySizes, profile.JobTitles, profile.Interests, profile.PositiveKeywords,
        profile.NegativeKeywords, ParseSources(profile.PlatformSuggestions), profile.NeedSignals);

    private static SourceType[] ParseSources(IEnumerable<string> values) =>
        values.Select(value => Enum.Parse<SourceType>(value)).ToArray();
}
