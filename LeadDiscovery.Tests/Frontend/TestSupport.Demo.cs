using LeadDiscovery.Web.ViewModels.Adapters.Demo;

namespace LeadDiscovery.Tests.Frontend;

internal static partial class TestSupport
{
    /// <summary>Her çağrıda taze, bağımsız bir DEMO veri kaynağı (durumlu olduğu için testler arası paylaşılmaz).</summary>
    public static DemoWorkspaceDataSource NewDemoSource(TimeProvider? time = null)
    {
        using var stream = File.OpenRead(WebFile(DemoWorkspaceDataSource.FixturePath));
        return new DemoWorkspaceDataSource(stream, time ?? new FixedTimeProvider(new DateTimeOffset(2026, 9, 30, 12, 0, 0, TimeSpan.Zero)));
    }
}

internal sealed class FixedTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _now;

    public FixedTimeProvider(DateTimeOffset now) => _now = now;

    public override DateTimeOffset GetUtcNow() => _now;
}
