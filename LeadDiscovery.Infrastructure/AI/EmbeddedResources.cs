namespace LeadDiscovery.Infrastructure.AI;

internal static class EmbeddedResources
{
    /// <summary>Altyapı derlemesine gömülü şema/fixture dosyasını okur; ad tek bir kaynakla eşleşmelidir.</summary>
    public static string Read(string fileName)
    {
        var assembly = typeof(EmbeddedResources).Assembly;
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("." + fileName, StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new FileNotFoundException($"Gömülü kaynak okunamadı: {fileName}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
