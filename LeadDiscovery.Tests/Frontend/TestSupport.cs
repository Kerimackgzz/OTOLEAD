namespace LeadDiscovery.Tests.Frontend;

internal static partial class TestSupport
{
    private static readonly Lazy<string> WebRoot = new(FindWebProject);

    /// <summary>LeadDiscovery.Web proje klasörü (fixture ve wwwroot dosyalarını okumak için).</summary>
    public static string WebProjectDirectory => WebRoot.Value;

    public static string WebFile(string relativePath) => Path.Combine(WebProjectDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));

    private static string FindWebProject()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "LeadDiscovery.Web", "LeadDiscovery.Web.csproj");
            if (File.Exists(candidate)) return Path.GetDirectoryName(candidate)!;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("LeadDiscovery.Web proje klasörü bulunamadı.");
    }
}
