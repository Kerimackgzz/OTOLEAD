namespace LeadDiscovery.Application.Abstractions.AI.Sources;

public enum SourceAccessMode
{
    MockOnly,
    OfficialApi,
    LicensedProvider,
    ManualImport,
    PublicWebWithPermission
}

public enum SourceAvailability
{
    Available,
    NotConfigured,
    RequiresApproval,
    RateLimited,
    Blocked
}

/// <summary>
/// Bir kaynağın erişim koşullarının makine-okunur özeti. Erişim koşullarını LLM değil bu katalog söyler.
/// <see cref="Availability"/> yalnızca izinli erişim gerçekten kurulduğunda <see cref="SourceAvailability.Available"/> olur.
/// </summary>
public sealed record SourceDescriptor
{
    public required SourceType SourceType { get; init; }

    public required string DisplayName { get; init; }

    public required SourceAccessMode AccessMode { get; init; }

    public required SourceAvailability Availability { get; init; }

    public required string AccessNotes { get; init; }

    public bool RequiresCredentials { get; init; }

    public bool IsMock => AccessMode == SourceAccessMode.MockOnly;
}
