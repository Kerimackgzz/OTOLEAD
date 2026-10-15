namespace LeadDiscovery.Application.Common;

public sealed record PageEnvelope<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    long TotalCount);
