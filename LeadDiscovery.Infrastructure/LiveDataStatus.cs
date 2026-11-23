namespace LeadDiscovery.Infrastructure;

/// <summary>
/// What is really live in this process. The UI shows its DEMO markers unless both the LLM and the candidate sources are
/// real; a record that is partly mock must never be presented as real.
/// </summary>
public sealed record LiveDataStatus(bool LlmIsLive, bool SourcesAreLive)
{
    public bool IsDemo => !LlmIsLive || !SourcesAreLive;
}
