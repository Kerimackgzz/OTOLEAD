using System.Xml.Linq;

namespace LeadDiscovery.Tests.Architecture;

public sealed class ProjectDependencyTests
{
    private static readonly string SolutionRoot = FindSolutionRoot();

    public static TheoryData<string, string[]> AllowedProjectReferences => new()
    {
        { "LeadDiscovery.Domain", [] },
        { "LeadDiscovery.Application", ["LeadDiscovery.Domain"] },
        { "LeadDiscovery.Infrastructure", ["LeadDiscovery.Application", "LeadDiscovery.Domain"] },
        { "LeadDiscovery.Web", ["LeadDiscovery.Application", "LeadDiscovery.Infrastructure"] }
    };

    [Theory]
    [MemberData(nameof(AllowedProjectReferences))]
    public void ProductionProjectsHaveOnlyTheAllowedDependencies(
        string projectName,
        string[] expectedReferences)
    {
        var document = LoadProject(projectName);
        var actualReferences = document
            .Descendants("ProjectReference")
            .Select(element => element.Attribute("Include")?.Value.Replace('\\', '/'))
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .Where(name => name is not null)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(expectedReferences.Order(StringComparer.Ordinal), actualReferences);
    }

    [Theory]
    [InlineData("LeadDiscovery.Domain")]
    [InlineData("LeadDiscovery.Application")]
    [InlineData("LeadDiscovery.Infrastructure")]
    [InlineData("LeadDiscovery.Web")]
    [InlineData("LeadDiscovery.Tests")]
    public void EveryProjectTargetsNet10(string projectName)
    {
        var targetFramework = LoadProject(projectName)
            .Descendants("TargetFramework")
            .Single()
            .Value;

        Assert.Equal("net10.0", targetFramework);
    }

    private static XDocument LoadProject(string projectName) =>
        XDocument.Load(Path.Combine(SolutionRoot, projectName, $"{projectName}.csproj"));

    private static string FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "LeadDiscovery.sln")))
            directory = directory.Parent;

        return directory?.FullName
            ?? throw new InvalidOperationException("Could not locate LeadDiscovery.sln from the test output directory.");
    }
}
