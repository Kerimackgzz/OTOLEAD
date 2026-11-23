using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Research;

namespace LeadDiscovery.Infrastructure.Integrations;

/// <summary>
/// Maps a requested <see cref="SourceType"/> to its adapter. Only the explicit DEMO source is real code; every
/// other catalog entry resolves to <see cref="UnavailableCandidateSource"/>, so a job asking for LinkedIn and the
/// like ends <c>Blocked</c> instead of silently returning nothing. No live platform is ever called.
/// </summary>
public sealed class CandidateSourceProvider : ICandidateSourceProvider
{
    private readonly Dictionary<SourceType, ICandidateSource> _sources;

    /// <param name="mock">The fictional DEMO source.</param>
    /// <param name="live">Adapters that are really configured (e.g. web search with an API key). A source type without
    /// an entry stays unavailable, so the job is Blocked instead of silently empty.</param>
    public CandidateSourceProvider(MockCandidateSource mock, IReadOnlyDictionary<SourceType, ICandidateSource>? live = null)
    {
        ArgumentNullException.ThrowIfNull(mock);
        _sources = Enum.GetValues<SourceType>().ToDictionary(
            sourceType => sourceType,
            sourceType => sourceType == SourceType.Mock
                ? mock
                : live is not null && live.TryGetValue(sourceType, out var adapter)
                    ? adapter
                    : (ICandidateSource)new UnavailableCandidateSource(
                        SourceCatalog.Find(sourceType)
                        ?? throw new InvalidOperationException($"Source catalog has no entry for {sourceType}.")));
        HasLiveSources = live is { Count: > 0 };
    }

    /// <summary>True when at least one real (non-mock) source is configured.</summary>
    public bool HasLiveSources { get; }

    public ICandidateSource Resolve(SourceType sourceType) =>
        _sources.TryGetValue(sourceType, out var source)
            ? source
            : throw new SourceUnavailableException(sourceType, SourceFailureKind.NotConfigured);
}
