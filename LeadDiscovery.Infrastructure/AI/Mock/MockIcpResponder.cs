using LeadDiscovery.Application.Abstractions.AI.Icp;
using LeadDiscovery.Application.Abstractions.AI;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeadDiscovery.Infrastructure.AI.Icp;
using LeadDiscovery.Infrastructure.AI.Prompts;

namespace LeadDiscovery.Infrastructure.AI.Mock;

/// <summary>
/// <c>icp.generate</c> için deterministik ÖRNEK çıktı üretir. Gerçek analiz DEĞİLDİR: satış modeline göre bir
/// fixture seçer, ülkeyi yalnızca girdiden alır, eksik girdileri işaretler ve özeti açıkça [ÖRNEK/MOCK] ile etiketler.
/// </summary>
internal static class MockIcpResponder
{
    private const string MockLabel = "[ÖRNEK/MOCK — gerçek AI analizi değil] ";

    private static readonly Dictionary<string, string> CountryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["uk"] = "GB",
        ["united kingdom"] = "GB",
        ["great britain"] = "GB",
        ["england"] = "GB",
        ["ingiltere"] = "GB",
        ["birleşik krallık"] = "GB",
        ["birlesik krallik"] = "GB",
        ["türkiye"] = "TR",
        ["turkiye"] = "TR",
        ["turkey"] = "TR",
        ["germany"] = "DE",
        ["almanya"] = "DE",
        ["usa"] = "US",
        ["united states"] = "US",
        ["abd"] = "US"
    };

    public static string Respond(LlmRequest request)
    {
        if (!request.Variables.TryGetValue("inputJson", out var inputJson))
            throw new LlmProviderException(LlmFailureKind.InvalidRequest);

        var input = JsonSerializer.Deserialize<IcpPromptInput>(inputJson, StructuredLlmClient.JsonOptions)
            ?? throw new LlmProviderException(LlmFailureKind.InvalidRequest);
        var language = request.Variables.GetValueOrDefault("outputLanguage", "Turkish");

        var fixtureName = input.Product.SalesModel == SalesModel.B2B
            ? "icp-proposal.b2b.sample.json"
            : "icp-proposal.b2c.sample.json";
        var node = JsonNode.Parse(EmbeddedResources.Read(fixtureName))!.AsObject();

        // Ülke girdide yoksa fixture'daki varsayılan ülke kullanılmaz: eksik bilgi uydurulmaz.
        node["countries"] = TryMapCountry(input.Product.Country, out var code) ? new JsonArray(code) : new JsonArray();

        node["missingInputs"] = new JsonArray(IcpProposalRules.DetectMissingInputs(input.Product, language)
            .Select(missing => (JsonNode)new JsonObject
            {
                ["field"] = missing.Field,
                ["suggestion"] = missing.Suggestion
            })
            .ToArray());

        node["reasoningSummary"] = MockLabel + node["reasoningSummary"]!.GetValue<string>();
        return node.ToJsonString();
    }

    private static bool TryMapCountry(string? country, out string code)
    {
        code = string.Empty;
        if (string.IsNullOrWhiteSpace(country))
            return false;

        // Önce bilinen adlar/takma adlar ("UK" ISO kodu değildir, GB'dir); sonra ISO alpha-2 olduğu gibi geçer.
        var trimmed = country.Trim();
        if (CountryNames.TryGetValue(trimmed, out code!))
            return true;

        if (trimmed.Length == 2 && trimmed.All(char.IsAsciiLetter))
        {
            code = trimmed.ToUpperInvariant();
            return true;
        }

        return false;
    }
}
