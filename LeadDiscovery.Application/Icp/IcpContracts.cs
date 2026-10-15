using LeadDiscovery.Application.Abstractions.AI.Sources;

namespace LeadDiscovery.Application.Icp;

public enum IcpProposalMode { Manual, Ai }

// Request records default every parameter so a missing JSON property reaches the service, which reports the
// contract's field-level messages (v1 section 12.4) instead of a generic deserialization failure.
public sealed record NormalizedIcpProfile(
    IReadOnlyList<string>? Segments = null,
    IReadOnlyList<string>? Countries = null,
    IReadOnlyList<string>? Industries = null,
    IReadOnlyList<string>? SubIndustries = null,
    IReadOnlyList<string>? CompanySizes = null,
    IReadOnlyList<string>? JobTitles = null,
    IReadOnlyList<string>? Interests = null,
    IReadOnlyList<string>? PositiveKeywords = null,
    IReadOnlyList<string>? NegativeKeywords = null,
    IReadOnlyList<SourceType>? PlatformSuggestions = null,
    IReadOnlyList<string>? NeedSignals = null);

public sealed record IcpProposeRequest(IcpProposalMode? Mode = null, string? AdditionalContext = null);

public sealed record IcpApproveRequest(
    Guid ProposalId = default,
    string? ProposalVersion = null,
    NormalizedIcpProfile? Profile = null);

public sealed record IcpProposalResponse(
    Guid ProposalId,
    Guid CampaignId,
    string ProposalVersion,
    int Revision,
    string Status,
    IcpProposalMode Mode,
    NormalizedIcpProfile Profile,
    string ReasoningSummary,
    string? Provider,
    string? Model,
    string? PromptVersion,
    bool IsMock,
    DateTimeOffset CreatedAt);

public sealed record ApprovedIcpResponse(
    Guid CampaignId,
    Guid ProposalId,
    string ProposalVersion,
    string ProfileVersion,
    int Revision,
    string Status,
    NormalizedIcpProfile Profile,
    bool IsMock,
    DateTimeOffset ApprovedAt);

/// <summary>
/// <c>GET /campaigns/{id}/icp</c>: the latest proposal, or its approved profile once approved (v1 §6.3).
/// <see cref="Status"/> is <c>Proposed</c> or <c>Approved</c>; the approval-only fields are null while proposed.
/// </summary>
public sealed record CurrentIcpResponse(
    Guid CampaignId,
    Guid ProposalId,
    string ProposalVersion,
    string? ProfileVersion,
    int Revision,
    string Status,
    IcpProposalMode Mode,
    NormalizedIcpProfile Profile,
    string ReasoningSummary,
    string? Provider,
    string? Model,
    string? PromptVersion,
    bool IsMock,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ApprovedAt);
