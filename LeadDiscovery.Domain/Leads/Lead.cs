namespace LeadDiscovery.Domain.Leads;

public sealed class Lead
{
    public Guid Id { get; set; }
    public Guid OwnerUserId { get; set; }
    public string SourceType { get; set; } = string.Empty;
    public string SourceExternalId { get; set; } = string.Empty;
    public string SourceKey { get; set; } = string.Empty;
    public string? SourceUrl { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string? CompanyName { get; set; }
    public string? JobTitle { get; set; }
    public string? Location { get; set; }
    public string? Industry { get; set; }
    public string? CompanySizeBand { get; set; }
    public DateTimeOffset CollectedAt { get; set; }
    public bool IsMock { get; set; }
    public List<LeadSignal> Signals { get; set; } = [];
    public List<CampaignLead> Campaigns { get; set; } = [];
}

public sealed class LeadSignal
{
    public Guid Id { get; set; }
    public Guid LeadId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string? SourceUrl { get; set; }
    public DateTimeOffset? ObservedAt { get; set; }
    public Lead Lead { get; set; } = null!;
}

public sealed class CampaignLead
{
    public Guid OwnerUserId { get; set; }
    public Guid CampaignId { get; set; }
    public Guid LeadId { get; set; }
    public string PrefilterDecision { get; set; } = string.Empty;
    public string? ReviewReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Lead Lead { get; set; } = null!;
    public LeadAnalysis? Analysis { get; set; }
}

public sealed class LeadAnalysis
{
    public Guid Id { get; set; }
    public Guid OwnerUserId { get; set; }
    public Guid CampaignId { get; set; }
    public Guid LeadId { get; set; }
    public string MetricsJson { get; set; } = "[]";
    public string NeedSignalsJson { get; set; } = "[]";
    public string EvidenceJson { get; set; } = "[]";
    public string UncertaintiesJson { get; set; } = "[]";
    public string WhyFitJson { get; set; } = "[]";
    public string WhyNotHigherJson { get; set; } = "[]";
    public string MissingDataJson { get; set; } = "[]";
    public string Summary { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string PromptVersion { get; set; } = string.Empty;
    public DateTimeOffset AnalysedAt { get; set; }
    public bool IsMock { get; set; }
    public int? TotalScore { get; set; }
    public string? Category { get; set; }
    public int Confidence { get; set; }
    public string BreakdownJson { get; set; } = "[]";
    public string WeightVersion { get; set; } = string.Empty;
    public CampaignLead CampaignLead { get; set; } = null!;
}
