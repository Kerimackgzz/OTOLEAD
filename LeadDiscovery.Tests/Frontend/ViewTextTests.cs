using LeadDiscovery.Web.ViewModels.Common;

namespace LeadDiscovery.Tests.Frontend;

public class LeadCategoryTests
{
    [Theory]
    [InlineData("Hot", LeadCategory.Hot)]
    [InlineData("warm", LeadCategory.Warm)]
    [InlineData("Potential", LeadCategory.Potential)]
    [InlineData("Cold", LeadCategory.Cold)]
    [InlineData("OutOfScope", LeadCategory.OutOfScope)]
    [InlineData("Bogus", LeadCategory.Unknown)]
    [InlineData("99", LeadCategory.Unknown)]      // sayısal enum değeri sızmaz
    [InlineData("", LeadCategory.Unknown)]
    [InlineData(null, LeadCategory.Unknown)]
    public void Parses_api_values(string? value, LeadCategory expected) =>
        Assert.Equal(expected, LeadCategoryExtensions.ParseCategory(value));

    [Fact]
    public void Every_category_has_label_range_and_distinct_css_class()
    {
        var all = Enum.GetValues<LeadCategory>();

        Assert.Equal(all.Length, all.Select(c => c.CssClass()).Distinct().Count());
        Assert.All(all, c => Assert.False(string.IsNullOrWhiteSpace(c.Label())));
        Assert.Equal("81–100", LeadCategory.Hot.ScoreRange());
        Assert.Equal("0–20", LeadCategory.OutOfScope.ScoreRange());
        Assert.Equal("Sıcak lead", LeadCategory.Hot.LongLabel());
        Assert.Equal("Hedef dışı", LeadCategory.OutOfScope.LongLabel());
    }

    [Fact]
    public void Filter_order_goes_from_hot_to_out_of_scope_without_unknown()
    {
        Assert.Equal(
            new[] { LeadCategory.Hot, LeadCategory.Warm, LeadCategory.Potential, LeadCategory.Cold, LeadCategory.OutOfScope },
            LeadCategoryExtensions.FilterOrder);
    }
}

public class ViewTextTests
{
    [Theory]
    [InlineData("https://example.com/a?b=1", "https://example.com/a?b=1")]
    [InlineData("http://example.com/", "http://example.com/")]
    [InlineData("https://user:password@example.com/private", null)]
    [InlineData("http://token@example.com/", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("JaVaScRiPt:alert(1)", null)]
    [InlineData("data:text/html;base64,PHNjcmlwdD4=", null)]
    [InlineData("vbscript:msgbox(1)", null)]
    [InlineData("//evil.example/x", null)]
    [InlineData("/relative/path", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void SafeUrl_allows_only_credential_free_absolute_http_and_https(string? value, string? expected) =>
        Assert.Equal(expected, ViewText.SafeUrl(value));

    [Theory]
    [InlineData(100, "Yüksek")]
    [InlineData(75, "Yüksek")]
    [InlineData(74, "Orta")]
    [InlineData(50, "Orta")]
    [InlineData(49, "Düşük")]
    [InlineData(0, "Düşük")]
    public void Confidence_levels(int value, string expected) => Assert.Equal(expected, ViewText.ConfidenceLevel(value));

    [Theory]
    [InlineData(35, 35, "100")]
    [InlineData(18, 20, "90")]
    [InlineData(0, 20, "0")]
    [InlineData(5, 0, "0")]
    [InlineData(50, 20, "100")]    // taşma %100'e kırpılır
    public void Percent_is_clamped(int value, int max, string expected) => Assert.Equal(expected, ViewText.Percent(value, max));

    [Fact]
    public void Unknown_criterion_is_shown_as_its_raw_key_rather_than_invented()
    {
        Assert.Equal("Satın alma niyeti", ViewText.Criterion("purchase_intent"));
        Assert.Equal("some_new_metric", ViewText.Criterion("some_new_metric"));
    }

    [Fact]
    public void Dates_use_utc_and_turkish_month_names_regardless_of_server_culture()
    {
        var value = new DateTimeOffset(2026, 9, 28, 23, 30, 0, TimeSpan.FromHours(-5));   // UTC'de 29 Eylül 04:30
        Assert.Equal("29 Eyl 2026", ViewText.Date(value));
        Assert.Equal("29 Eyl 2026 04:30 UTC", ViewText.DateTime(value));
    }

    [Theory]
    [InlineData("High", "Yüksek niyet")]
    [InlineData("Medium", "Orta niyet")]
    [InlineData("Low", "Düşük niyet")]
    [InlineData(null, "Niyet belirsiz")]
    [InlineData("???", "Niyet belirsiz")]
    public void Intent_labels(string? value, string expected) => Assert.Equal(expected, ViewText.Intent(value));
}
