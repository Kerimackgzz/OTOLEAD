using System.Text;
using System.Text.Json.Nodes;
using LeadDiscovery.Web.ViewModels.Adapters;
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

    /// <summary>
    /// Fintech kampanyasındaki <paramref name="leadNumber"/>. adayı puansız yapar: tüm metrikler null (kanıt yok), toplam skor ve
    /// kategori null (v1 §9). Fixture'daki tutarlılık kuralları korunur, skor uydurulmaz.
    /// </summary>
    public static void MakeUnscored(JsonNode root, int leadNumber)
    {
        var lead = root["leads"]![0]!["items"]!.AsArray().Single(item => (string?)item!["leadId"] == DemoIds.Lead(leadNumber))!["detail"]!;
        foreach (var metric in lead["analysis"]!["metrics"]!.AsArray())
        {
            metric!["value"] = null;
            metric["evidenceIds"] = new JsonArray();
        }

        foreach (var signal in lead["analysis"]!["needSignals"]!.AsArray()) signal!["evidenceIds"] = new JsonArray();
        foreach (var item in lead["score"]!["breakdown"]!.AsArray())
        {
            item!["rawScore"] = null;
            item["weight"] = 0;
            item["weightedScore"] = null;
        }

        lead["score"]!["totalScore"] = null;
        lead["score"]!["category"] = null;
        lead["score"]!["confidence"] = 0;
    }

    /// <summary>
    /// Fintech kampanyasındaki <paramref name="leadNumber"/>. adayı "henüz analiz edilmedi" yapar (v1 §11.1): detayda
    /// <c>analysis</c> ve <c>score</c> null'dır; aday ve ön filtre kalır. Bu, "tüm metrikler null" durumundan (<see cref="MakeUnscored"/>) farklıdır.
    /// </summary>
    public static void MakeUnanalysed(JsonNode root, int leadNumber)
    {
        var lead = root["leads"]![0]!["items"]!.AsArray().Single(item => (string?)item!["leadId"] == DemoIds.Lead(leadNumber))!["detail"]!.AsObject();
        lead["analysis"] = null;
        lead["score"] = null;
    }

    /// <summary>Fintech kampanyasındaki ilk adayları kopyalayarak toplam sayıyı artırır (sayfalama sınaması). Kimlikler benzersiz kalır.</summary>
    public static void CloneLeads(JsonNode root, int copies)
    {
        var campaign = root["campaigns"]!.AsArray().Single(c => (string?)c!["id"] == DemoIds.FintechCampaign)!;
        var items = root["leads"]![0]!["items"]!.AsArray();
        var sources = items.Take(copies).ToList();
        for (var i = 0; i < sources.Count; i++)
        {
            var copy = JsonNode.Parse(sources[i]!.ToJsonString())!;
            var id = DemoIds.Lead(100 + i);
            copy["leadId"] = id;
            copy["detail"]!["candidate"]!["id"] = id;
            copy["detail"]!["candidate"]!["displayName"] = $"demo_kopya_{i + 1:D2}";
            items.Add(copy);
        }

        campaign["leadCount"] = items.Count;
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

/// <summary>Düz GET .../icp yanıtını (v1 §6.3) testlerde öneri ve onay görünümü olarak okur.</summary>
internal static class CurrentIcpTestExtensions
{
    public static IcpProposalDto AsProposal(this CurrentIcpDto c) => new(
        c.ProposalId, c.CampaignId, c.ProposalVersion, c.Revision, c.IsApproved ? "Proposed" : c.Status, c.Mode, c.Profile,
        c.ReasoningSummary, c.Provider, c.Model, c.PromptVersion, c.IsMock, c.CreatedAt);

    public static ApprovedIcpDto? AsApproved(this CurrentIcpDto c) => c.IsApproved
        ? new ApprovedIcpDto(c.CampaignId, c.ProposalId, c.ProposalVersion, c.ProfileVersion!, c.Revision, c.Status, c.Profile, c.IsMock, c.ApprovedAt!.Value)
        : null;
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
