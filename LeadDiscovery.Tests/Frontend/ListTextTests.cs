using LeadDiscovery.Web.ViewModels.Common;

namespace LeadDiscovery.Tests.Frontend;

public class ListTextTests
{
    [Fact]
    public void Split_trims_removes_empty_and_case_insensitive_duplicates()
    {
        var items = ListText.Split(" a \r\n\r\nB\nb\n  \nİstanbul\nistanbul");

        Assert.Equal(new[] { "a", "B", "İstanbul" }, items);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n  ")]
    public void Split_of_blank_input_is_empty(string? text) => Assert.Empty(ListText.Split(text));

    [Fact]
    public void Validate_rejects_too_many_and_too_long_values()
    {
        Assert.NotNull(ListText.Validate(string.Join("\n", Enumerable.Range(0, 41).Select(i => "x" + i)), "Etiket"));
        Assert.NotNull(ListText.Validate(new string('x', 81), "Etiket"));
        Assert.Null(ListText.Validate(string.Join("\n", Enumerable.Range(0, 40).Select(i => "x" + i)), "Etiket"));
        Assert.Null(ListText.Validate(new string('x', 80), "Etiket"));
    }
}
