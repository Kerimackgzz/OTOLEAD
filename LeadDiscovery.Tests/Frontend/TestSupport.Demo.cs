using System.Text;
using System.Text.Json.Nodes;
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

    /// <summary>Fixture JSON'unu değiştirerek (örn. puansız aday) taze bir kaynak üretir; depodaki dosyaya dokunmaz.</summary>
    public static DemoWorkspaceDataSource NewDemoSourceWith(Action<JsonNode> mutate)
    {
        var node = JsonNode.Parse(File.ReadAllText(WebFile(DemoWorkspaceDataSource.FixturePath)))!;
        mutate(node);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(node.ToJsonString()));
        return new DemoWorkspaceDataSource(stream, new FixedTimeProvider(new DateTimeOffset(2026, 9, 30, 12, 0, 0, TimeSpan.Zero)));
    }

    /// <summary>docs/api-contracts/v1.md gibi depo kökündeki dosyalar.</summary>
    public static string RepoFile(string relativePath)
    {
        var dir = new DirectoryInfo(WebProjectDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }

        throw new FileNotFoundException($"Depo kökünde bulunamadı: {relativePath}");
    }
}

/// <summary>DEMO fixture'ındaki sabit (kurgusal) kimlikler. Arayüz kimlikleri opak kabul eder; testler bu sabitleri kullanır.</summary>
internal static class DemoIds
{
    public const string FintechCampaign = "c0a00000-0000-4000-8000-000000000001";
    public const string B2BCampaign = "c0a00000-0000-4000-8000-000000000002";
    public const string FintechProduct = "d0a00000-0000-4000-8000-000000000001";
    public const string B2BProduct = "d0a00000-0000-4000-8000-000000000002";
    public const string FintechProposal = "e0a00000-0000-4000-8000-000000000001";
    public const string B2BProposal = "e0a00000-0000-4000-8000-000000000002";

    public static string Lead(int number) => $"f0a00000-0000-4000-8000-{number:D12}";

    /// <summary>Var olmayan ama geçerli biçimli kimlik.</summary>
    public const string Unknown = "99999999-9999-4999-8999-999999999999";
}

internal sealed class FixedTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _now;

    public FixedTimeProvider(DateTimeOffset now) => _now = now;

    public override DateTimeOffset GetUtcNow() => _now;
}
