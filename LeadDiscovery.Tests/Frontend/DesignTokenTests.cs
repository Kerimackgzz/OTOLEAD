using System.Globalization;
using System.Text.RegularExpressions;

namespace LeadDiscovery.Tests.Frontend;

/// <summary>
/// Tasarım tokenlarının (wwwroot/css/tokens.css) erişilebilirlik ve tutarlılık garantileri.
/// Yeni bir renk eklendiğinde/değiştiğinde kontrast düşerse burada kırmızıya döner.
/// </summary>
public class DesignTokenTests
{
    private static readonly string Css = File.ReadAllText(TestSupport.WebFile("wwwroot/css/tokens.css"));

    private static Dictionary<string, string> Variables(string block) =>
        Regex.Matches(block, @"--([a-z0-9-]+):\s*([^;]+);")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Trim());

    /// <summary>Verilen başlangıçtan sonraki ilk süslü parantez bloğunun içeriği.</summary>
    private static string Block(string startPattern)
    {
        var start = Regex.Match(Css, startPattern);
        Assert.True(start.Success, $"Blok bulunamadı: {startPattern}");
        var i = Css.IndexOf('{', start.Index) + 1;
        var begin = i;
        for (var depth = 1; depth > 0 && i < Css.Length; i++)
            depth += Css[i] == '{' ? 1 : Css[i] == '}' ? -1 : 0;
        return Css[begin..(i - 1)];
    }

    private static Dictionary<string, string> Light => Variables(Block(@"(?m)^:root\s*\{"));
    private static Dictionary<string, string> DarkMedia => Variables(Block(@":root:not\(\[data-theme=""light""\]\)"));
    private static Dictionary<string, string> DarkAttribute => Variables(Block(@":root\[data-theme=""dark""\]\s*\{"));
    private static Dictionary<string, string> Dark => Light.Concat(DarkAttribute).GroupBy(kv => kv.Key).ToDictionary(g => g.Key, g => g.Last().Value);

    private static double Luminance(string hex)
    {
        hex = hex.TrimStart('#');
        double Channel(int index)
        {
            var c = int.Parse(hex.AsSpan(index * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(0) + 0.7152 * Channel(1) + 0.0722 * Channel(2);
    }

    private static double Contrast(string a, string b)
    {
        var (hi, lo) = (Math.Max(Luminance(a), Luminance(b)), Math.Min(Luminance(a), Luminance(b)));
        return (hi + 0.05) / (lo + 0.05);
    }

    public static TheoryData<string, string, double> Pairs()
    {
        var data = new TheoryData<string, string, double>();
        const double text = 4.5, ui = 3.0;

        foreach (var bg in new[] { "bg", "surface", "surface-2" })
            foreach (var fg in new[] { "text", "text-2", "text-muted", "accent-text", "cat-out-fg" })
                data.Add(fg, bg, text);

        data.Add("text", "surface-hover", text);
        data.Add("text-2", "surface-hover", text);
        data.Add("accent-fg", "accent", text);
        data.Add("accent-fg", "accent-hover", text);
        data.Add("accent-soft-fg", "accent-soft", text);
        data.Add("accent-text", "accent-soft", text);

        foreach (var cat in new[] { "hot", "warm", "potential", "cold" })
            data.Add($"cat-{cat}-fg", $"cat-{cat}-bg", text);
        foreach (var status in new[] { "ok", "warn", "danger", "info" })
            data.Add($"{status}-fg", $"{status}-bg", text);

        // Metin olmayan öğeler (WCAG 1.4.11): form kontrol sınırı, odak halkası, ölçer dolgusu.
        foreach (var bg in new[] { "surface", "bg" })
        {
            data.Add("control-border", bg, ui);
            data.Add("focus", bg, ui);
        }
        data.Add("data", "data-track", ui);
        data.Add("data", "surface", ui);
        return data;
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Light_theme_pairs_meet_wcag_contrast(string fg, string bg, double required)
    {
        var tokens = Light;
        Assert.True(Contrast(tokens[fg], tokens[bg]) >= required,
            $"{fg} {tokens[fg]} on {bg} {tokens[bg]} = {Contrast(tokens[fg], tokens[bg]):0.00} (gerekli {required})");
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Dark_theme_pairs_meet_wcag_contrast(string fg, string bg, double required)
    {
        var tokens = Dark;
        Assert.True(Contrast(tokens[fg], tokens[bg]) >= required,
            $"{fg} {tokens[fg]} on {bg} {tokens[bg]} = {Contrast(tokens[fg], tokens[bg]):0.00} (gerekli {required})");
    }

    [Fact]
    public void Dark_theme_is_defined_identically_for_the_system_preference_and_the_manual_switch()
    {
        var media = DarkMedia;
        var attribute = DarkAttribute;

        Assert.NotEmpty(media);
        Assert.Equal(media.OrderBy(kv => kv.Key), attribute.OrderBy(kv => kv.Key));
    }

    [Fact]
    public void Dark_theme_overrides_every_color_token_of_the_light_theme()
    {
        var nonColor = new Regex(@"^(font|text-(xs|sm|base|lg|xl|2xl)|space-|radius|header-height)");
        var missing = Light.Keys.Where(k => !nonColor.IsMatch(k) && !DarkAttribute.ContainsKey(k)).ToList();

        Assert.True(missing.Count == 0, "Koyu temada tanımsız kalan token(lar): " + string.Join(", ", missing));
    }

    [Fact]
    public void Lead_category_tokens_exist_for_every_tier_in_both_themes()
    {
        foreach (var tokens in new[] { Light, Dark })
            foreach (var tier in new[] { "hot", "warm", "potential", "cold", "out" })
                foreach (var part in new[] { "bg", "fg", "bd" })
                    Assert.True(tokens.ContainsKey($"cat-{tier}-{part}"), $"cat-{tier}-{part} eksik");
    }

    [Fact]
    public void Stylesheets_reference_color_roles_not_raw_hex_values()
    {
        // Bileşen/sayfa katmanları yalnızca token kullanır; ham renk değeri tema desteğini bozar.
        // tokens.css renk değerlerinin tanımlandığı tek yerdir; wwwroot/css altındaki diğer tüm dosyalar (sayfa katmanları dahil) denetlenir.
        var files = Directory.GetFiles(TestSupport.WebFile("wwwroot/css"), "*.css")
            .Where(f => !string.Equals(Path.GetFileName(f), "tokens.css", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(files);

        foreach (var file in files)
        {
            var css = File.ReadAllText(file);
            var withoutComments = Regex.Replace(css, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
            var hex = Regex.Matches(withoutComments, @"#[0-9a-fA-F]{3,8}\b").Select(m => m.Value).Distinct().ToList();

            Assert.True(hex.Count == 0, $"{Path.GetFileName(file)} ham renk içeriyor: {string.Join(", ", hex)}");
        }
    }
}
