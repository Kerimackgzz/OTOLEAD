namespace LeadDiscovery.Domain.Icp;

public sealed class IcpProposal
{
    public Guid Id { get; set; }
    public Guid OwnerUserId { get; set; }
    public Guid CampaignId { get; set; }
    public string ProposalVersion { get; set; } = string.Empty;
    public int Revision { get; set; }
    public string Mode { get; set; } = string.Empty;
    public string[] Segments { get; set; } = [];
    public string[] Countries { get; set; } = [];
    public string[] Industries { get; set; } = [];
    public string[] SubIndustries { get; set; } = [];
    public string[] CompanySizes { get; set; } = [];
    public string[] JobTitles { get; set; } = [];
    public string[] Interests { get; set; } = [];
    public string[] PositiveKeywords { get; set; } = [];
    public string[] NegativeKeywords { get; set; } = [];
    public string[] PlatformSuggestions { get; set; } = [];
    public string[] NeedSignals { get; set; } = [];
    public string ReasoningSummary { get; set; } = string.Empty;
    public string? Provider { get; set; }
    public string? Model { get; set; }
    public string? PromptVersion { get; set; }
    public bool IsMock { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public IcpApproval? Approval { get; set; }
}

public sealed class IcpApproval
{
    public Guid Id { get; set; }
    public Guid OwnerUserId { get; set; }
    public Guid CampaignId { get; set; }
    public Guid ProposalId { get; set; }
    public string ProfileVersion { get; set; } = string.Empty;
    public int Revision { get; set; }
    public string[] Segments { get; set; } = [];
    public string[] Countries { get; set; } = [];
    public string[] Industries { get; set; } = [];
    public string[] SubIndustries { get; set; } = [];
    public string[] CompanySizes { get; set; } = [];
    public string[] JobTitles { get; set; } = [];
    public string[] Interests { get; set; } = [];
    public string[] PositiveKeywords { get; set; } = [];
    public string[] NegativeKeywords { get; set; } = [];
    public string[] PlatformSuggestions { get; set; } = [];
    public string[] NeedSignals { get; set; } = [];
    public bool IsMock { get; set; }
    public DateTimeOffset ApprovedAt { get; set; }
    public IcpProposal Proposal { get; set; } = null!;
}
