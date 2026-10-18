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

    public CandidateSourceProvider(MockCandidateSource mock)
    {
        ArgumentNullException.ThrowIfNull(mock);
        _sources = Enum.GetValues<SourceType>().ToDictionary(
            sourceType => sourceType,
            sourceType => sourceType == SourceType.Mock
                ? mock
                : (ICandidateSource)new UnavailableCandidateSource(
                    SourceCatalog.Find(sourceType)
                    ?? throw new InvalidOperationException($"Source catalog has no entry for {sourceType}.")));
    }

    public ICandidateSource Resolve(SourceType sourceType) =>
        _sources.TryGetValue(sourceType, out var source)
            ? source
            : throw new SourceUnavailableException(sourceType, SourceFailureKind.NotConfigured);
}
