using System.Text.RegularExpressions;

namespace LeadDiscovery.Infrastructure.AI.Prompts;

/// <summary>
/// Sürümlü prompt şablonu. <c>{{ad}}</c> yer tutucuları değişkenlerle doldurulur; eksik değişken hata verir.
/// Kullanıcı girdisi şablona düz metin olarak değil, JSON kodlanmış veri olarak verilmelidir
/// (prompt enjeksiyonuna karşı ilk savunma hattı).
/// </summary>
public sealed partial record PromptTemplate(
    string Id,
    string Version,
    string SystemPrompt,
    string UserTemplate,
    string OutputSchemaJson,
    int? MaxOutputTokens = null)
{
    /// <summary>Loglarda, izlenebilirlikte ve <c>PromptVersions</c> kaydında kullanılacak tam kimlik, ör. <c>icp.generate@1.0.0</c>.</summary>
    public string VersionId => $"{Id}@{Version}";

    public string RenderUser(IReadOnlyDictionary<string, string> variables) =>
        PlaceholderPattern().Replace(UserTemplate, match =>
            variables.TryGetValue(match.Groups[1].Value, out var value)
                ? value
                : throw new ArgumentException($"Prompt '{VersionId}' için '{match.Groups[1].Value}' değişkeni eksik.", nameof(variables)));

    [GeneratedRegex(@"\{\{(\w+)\}\}")]
    private static partial Regex PlaceholderPattern();
}
