using LeadDiscovery.Infrastructure.AI.Prompts;

namespace LeadDiscovery.Tests.AI;

public sealed class PromptTemplateTests
{
    [Fact]
    public void VersionIdCombinesIdAndVersion()
    {
        Assert.Equal("test.echo@1.0.0", TestSupport.EchoPrompt().VersionId);
    }

    [Fact]
    public void RenderReplacesEveryPlaceholderOccurrence()
    {
        var template = new PromptTemplate("t", "1", "s", "{{a}} and {{a}} and {{b}}", "{}");

        var rendered = template.RenderUser(new Dictionary<string, string> { ["a"] = "X", ["b"] = "Y" });

        Assert.Equal("X and X and Y", rendered);
    }

    [Fact]
    public void RenderDoesNotReinterpretPlaceholdersInsideSubstitutedValues()
    {
        var template = new PromptTemplate("t", "1", "s", "{{a}} {{b}}", "{}");

        var rendered = template.RenderUser(new Dictionary<string, string> { ["a"] = "{{b}}", ["b"] = "Y" });

        Assert.Equal("{{b}} Y", rendered);
    }

    [Fact]
    public void MissingVariableFailsAndNamesTheVariable()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            TestSupport.EchoPrompt().RenderUser(new Dictionary<string, string>()));

        Assert.Contains("name", exception.Message);
        Assert.Contains("test.echo@1.0.0", exception.Message);
    }
}
