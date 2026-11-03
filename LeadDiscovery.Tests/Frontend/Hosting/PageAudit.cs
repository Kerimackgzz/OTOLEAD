using System.Globalization;
using AngleSharp.Dom;

namespace LeadDiscovery.Tests.Frontend.Hosting;

/// <summary>
/// Her sayfaya uygulanan makine denetimli erişilebilirlik ve yapı kuralları.
/// Aşama testleri (kabuk, kampanya, lead) kendi sayfa listeleriyle bu kuralları çağırır.
/// </summary>
internal static class PageAudit
{
    public static void AssertAll(IDocument doc, string url)
    {
        AssertDocumentBasics(doc);
        AssertHeadingsNeverSkip(doc, url);
        AssertControlsAreNamed(doc, url);
        AssertIdsUniqueAndReferencesResolve(doc);
        AssertInteractiveElementsAreNamed(doc);
        AssertDemoDisclosed(doc);
        AssertLocalAssetsExist(doc);
    }

    public static void AssertDocumentBasics(IDocument doc)
    {
        Assert.Equal("tr", doc.DocumentElement.GetAttribute("lang"));
        Assert.NotNull(doc.QuerySelector("meta[name=viewport]"));
        Assert.Contains("LeadDiscovery", doc.Title, StringComparison.Ordinal);
        Assert.Single(doc.QuerySelectorAll("main#main"));
        Assert.NotNull(doc.QuerySelector("a.skip-link[href='#main']"));
        Assert.NotNull(doc.QuerySelector("header nav[aria-label]"));
        Assert.Single(doc.QuerySelectorAll("h1"));
    }

    public static void AssertHeadingsNeverSkip(IDocument doc, string url)
    {
        var levels = doc.QuerySelectorAll("h1,h2,h3,h4,h5,h6")
            .Select(h => int.Parse(h.TagName[1..], CultureInfo.InvariantCulture))
            .ToList();

        Assert.Equal(1, levels[0]);
        for (var i = 1; i < levels.Count; i++)
            Assert.True(levels[i] <= levels[i - 1] + 1, $"Başlık sırası atlıyor: h{levels[i - 1]} → h{levels[i]} ({url})");
    }

    public static void AssertControlsAreNamed(IDocument doc, string url)
    {
        var controls = doc.QuerySelectorAll("input:not([type=hidden]):not([type=submit]):not([type=button]), select, textarea");
        Assert.NotEmpty(controls);

        foreach (var control in controls)
        {
            var id = control.Id;
            var named =
                !string.IsNullOrWhiteSpace(control.GetAttribute("aria-label"))
                || control.HasAttribute("aria-labelledby")
                || (!string.IsNullOrEmpty(id) && doc.QuerySelector($"label[for='{id}']") is not null)
                || control.Closest("label") is not null;

            Assert.True(named, $"Etiketsiz alan: <{control.TagName.ToLowerInvariant()} name=\"{control.GetAttribute("name")}\" id=\"{id}\"> ({url})");
        }
    }

    public static void AssertIdsUniqueAndReferencesResolve(IDocument doc)
    {
        var duplicates = doc.QuerySelectorAll("[id]").GroupBy(e => e.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(duplicates.Count == 0, "Yinelenen id: " + string.Join(", ", duplicates));

        foreach (var attribute in new[] { "aria-labelledby", "aria-controls", "aria-describedby" })
            foreach (var element in doc.QuerySelectorAll($"[{attribute}]"))
                foreach (var target in element.GetAttribute(attribute)!.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    Assert.True(doc.GetElementById(target) is not null, $"{attribute}=\"{target}\" hedefi yok");
    }

    public static void AssertInteractiveElementsAreNamed(IDocument doc)
    {
        foreach (var button in doc.QuerySelectorAll("button"))
            Assert.True(!string.IsNullOrWhiteSpace(button.TextContent) || button.HasAttribute("aria-label"), $"Adsız düğme: {button.OuterHtml}");

        foreach (var link in doc.QuerySelectorAll("a"))
        {
            Assert.True(link.HasAttribute("href"), $"href'siz bağlantı: {link.OuterHtml}");
            Assert.True(!string.IsNullOrWhiteSpace(link.TextContent) || link.HasAttribute("aria-label"), $"Adsız bağlantı: {link.OuterHtml}");
        }

        foreach (var table in doc.QuerySelectorAll("table"))
        {
            Assert.NotNull(table.QuerySelector("caption"));
            Assert.NotEmpty(table.QuerySelectorAll("thead th[scope=col]"));
        }

        Assert.DoesNotContain(doc.QuerySelectorAll("[tabindex]"), e => int.Parse(e.GetAttribute("tabindex")!, CultureInfo.InvariantCulture) > 0);
        Assert.Empty(doc.QuerySelectorAll("img:not([alt])"));
    }

    /// <summary>Sayfanın başvurduğu yerel stil/betik dosyaları wwwroot altında gerçekten bulunmalı (kırık varlık bağlantısı olmasın).</summary>
    public static void AssertLocalAssetsExist(IDocument doc)
    {
        var references = doc.QuerySelectorAll("link[rel=stylesheet][href], script[src]")
            .Select(e => e.GetAttribute("href") ?? e.GetAttribute("src")!)
            .Where(u => u.StartsWith('/') && !u.StartsWith("//", StringComparison.Ordinal));

        foreach (var reference in references)
        {
            var path = reference.Split('?')[0];
            Assert.True(File.Exists(TestSupport.WebFile("wwwroot" + path)), $"Kırık varlık bağlantısı: {reference}");
        }
    }

    public static void AssertDemoDisclosed(IDocument doc)
    {
        var banner = doc.QuerySelector("section.demo-banner[aria-label]");
        Assert.NotNull(banner);
        // Bant neyin örnek olduğunu (yapay zekâ ve aday kaynağı) söyler; kalıcı kayıtları örnek diye göstermez.
        Assert.Contains("aday kaynağı örnektir", banner.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("yeniden başlayana", banner.TextContent, StringComparison.Ordinal);
        Assert.Contains("DEMO", doc.QuerySelector("footer")!.TextContent, StringComparison.Ordinal);
    }
}
