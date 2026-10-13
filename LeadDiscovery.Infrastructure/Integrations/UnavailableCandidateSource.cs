using LeadDiscovery.Application.Abstractions.AI.Sources;

namespace LeadDiscovery.Infrastructure.Integrations;

/// <summary>
/// Adaptörü olmayan veya erişimi kurulmamış gerçek kaynak için yer tutucu. Hiçbir zaman boş başarılı sonuç dönmez:
/// her çağrı katalogdaki erişim durumuna uygun tipli <see cref="SourceUnavailableException"/> fırlatır, böylece
/// araştırma işi "aday bulunamadı" yerine <c>Blocked</c> olur. Canlı çağrı yapmaz, hiçbir şey çekmez.
/// </summary>
public sealed class UnavailableCandidateSource : ICandidateSource
{
    public UnavailableCandidateSource(SourceDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (descriptor.Availability == SourceAvailability.Available)
            throw new ArgumentException("Kullanılabilir bir kaynak için UnavailableCandidateSource kullanılamaz.", nameof(descriptor));

        Descriptor = descriptor;
    }

    public SourceDescriptor Descriptor { get; }

    public Task<CandidateSearchResult> SearchAsync(CandidateSearchQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var kind = Descriptor.Availability switch
        {
            SourceAvailability.NotConfigured => SourceFailureKind.NotConfigured,
            SourceAvailability.RateLimited => SourceFailureKind.RateLimited,
            _ => SourceFailureKind.PermissionDenied
        };

        throw new SourceUnavailableException(Descriptor.SourceType, kind);
    }
}
