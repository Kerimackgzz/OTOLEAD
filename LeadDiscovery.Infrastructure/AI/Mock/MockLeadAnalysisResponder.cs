using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Infrastructure.AI.Prompts;
using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Infrastructure.AI.Mock;

/// <summary>
/// <c>lead.analyze</c> için deterministik ÖRNEK çıktı üretir. Gerçek analiz DEĞİLDİR: adayın girdideki alanlarını ve herkese
/// açık sinyallerini ICP anahtar kelimeleriyle kurallara göre eşler. Kanıt yalnızca girdideki sinyal ve profil alanlarından
/// gelir; kanıtı olmayan kriter <c>null</c> kalır (sıfır uydurulmaz); toplam skor/kategori/güven üretilmez; özet açıkça
/// [ÖRNEK/MOCK] ile etiketlenir. Aynı girdi her zaman aynı çıktıyı verir. Mock çıktının dili Türkçedir.
/// </summary>
internal static class MockLeadAnalysisResponder
{
    private const string MockLabel = "[ÖRNEK/MOCK — gerçek AI analizi değil] ";
    private const string ProfileEvidenceId = "ev-profile";
    private const int MaxSignals = 6;
    private const int MaxText = 280;
    private const string NoEvidence = "Bu kriter için girdide kanıt yok.";

    private static readonly string[] IntentPhrases =
        ["looking for", "evaluating", "comparing", "considering", "need ", "hiring", "asking", "recommend", "searching"];

    private static readonly (string Criterion, string Label)[] Criteria =
    [
        ("purchase_intent", "satın alma niyeti"),
        ("need_signal", "ihtiyaç sinyali"),
        ("product_fit", "ürün uyumu"),
        ("customer_fit", "müşteri profili uyumu"),
        ("decision_authority", "karar yetkisi"),
        ("price_fit", "fiyat uyumu"),
        ("interest_fit", "ilgi alanı uyumu"),
        ("activity", "aktivite"),
        ("purchase_timing", "satın alma zamanlaması")
    ];

    public static string Respond(LlmRequest request)
    {
        if (!request.Variables.TryGetValue("inputJson", out var inputJson))
            throw new LlmProviderException(LlmFailureKind.InvalidRequest);

        var input = JsonSerializer.Deserialize<LeadAnalyzePromptInput>(inputJson, StructuredLlmClient.JsonOptions)
            ?? throw new LlmProviderException(LlmFailureKind.InvalidRequest);
        var candidate = input.Candidate;
        var icp = input.ApprovedIcp;

        var signals = candidate.PublicSignals.Take(MaxSignals)
            .Select((signal, index) => new Evidence(
                $"ev-{index + 1}",
                Truncate(signal.Text),
                SafeUrl(signal.SourceUrl) ?? SafeUrl(candidate.SourceUrl),
                signal.ObservedAt,
                signal.Text))
            .ToList();

        var profileParts = new[] { candidate.JobTitle, candidate.CompanyName, candidate.CompanySizeBand, candidate.Industry, candidate.Location }
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .ToList();
        var evidence = new List<Evidence>(signals);
        if (profileParts.Count > 0)
            evidence.Add(new Evidence(ProfileEvidenceId, Truncate("Profil alanları: " + string.Join(", ", profileParts)), SafeUrl(candidate.SourceUrl), null, string.Empty));

        var metrics = BuildMetrics(candidate, icp, signals, profileParts.Count > 0);
        return Serialize(candidate, signals, evidence, metrics);
    }

    private static List<Metric> BuildMetrics(LeadAnalyzePromptCandidate candidate, LeadAnalysisIcp icp, List<Evidence> signals, bool hasProfile)
    {
        var positive = Terms(icp.PositiveKeywords);
        var negative = Terms(icp.NegativeKeywords);
        var interests = Terms(icp.Interests);

        var byPositive = signals.Where(signal => Count(signal.RawText, positive) > 0).ToList();
        var byNegative = signals.Where(signal => Count(signal.RawText, negative) > 0).ToList();
        var byIntent = signals.Where(signal => IntentPhrases.Any(phrase => signal.RawText.Contains(phrase, StringComparison.OrdinalIgnoreCase))).ToList();
        var byInterest = signals.Where(signal => Count(signal.RawText, interests) > 0).ToList();
        var byTime = signals.Where(signal => signal.ObservedAt is not null).ToList();
        var needSignals = signals.Where(signal => byPositive.Contains(signal) || byIntent.Contains(signal)).ToList();

        var metrics = new Dictionary<string, Metric>();
        metrics["purchase_intent"] = byIntent.Count > 0
            ? Value(Math.Min(85, 45 + (15 * byIntent.Count)), byIntent, "Girdideki paylaşımlarda açık arama/değerlendirme ifadeleri var.")
            : Empty();
        metrics["need_signal"] = needSignals.Count > 0
            ? Value(Math.Min(90, 40 + (15 * needSignals.Count)), needSignals, "Paylaşımlar ICP anahtar kelimeleriyle veya arama ifadeleriyle eşleşiyor.")
            : Empty();
        metrics["product_fit"] = byNegative.Count > 0
            ? Value(10, byNegative, "Girdideki paylaşım ICP'nin negatif anahtar kelimeleriyle eşleşiyor.")
            : byPositive.Count > 0
                ? Value(Math.Min(90, 45 + (15 * byPositive.Sum(signal => Count(signal.RawText, positive)))), byPositive, "Paylaşımlar ürünün pozitif anahtar kelimeleriyle eşleşiyor.")
                : Empty();
        metrics["customer_fit"] = CustomerFit(candidate, icp, hasProfile);
        metrics["decision_authority"] = DecisionAuthority(candidate, icp, hasProfile);
        metrics["price_fit"] = Empty();
        metrics["interest_fit"] = byInterest.Count > 0
            ? Value(Math.Min(85, 40 + (15 * byInterest.Sum(signal => Count(signal.RawText, interests)))), byInterest, "Paylaşımlar ICP ilgi alanlarıyla eşleşiyor.")
            : Empty();
        metrics["activity"] = byTime.Count > 0
            ? Value(Math.Min(90, 30 + (20 * byTime.Count)), byTime, "Girdide tarihli herkese açık paylaşımlar var.")
            : Empty();
        metrics["purchase_timing"] = Empty();

        return Criteria.Select(item => metrics[item.Criterion] with { Criterion = item.Criterion }).ToList();
    }

    private static Metric CustomerFit(LeadAnalyzePromptCandidate candidate, LeadAnalysisIcp icp, bool hasProfile)
    {
        var comparable = 0;
        var hits = 0;

        if (icp.CompanySizes.Count > 0 && !string.IsNullOrWhiteSpace(candidate.CompanySizeBand))
        {
            comparable++;
            hits += icp.CompanySizes.Any(size => string.Equals(size, candidate.CompanySizeBand, StringComparison.OrdinalIgnoreCase)) ? 1 : 0;
        }

        if (icp.Industries.Count > 0 && !string.IsNullOrWhiteSpace(candidate.Industry))
        {
            comparable++;
            hits += icp.Industries.Any(industry => candidate.Industry.Contains(industry, StringComparison.OrdinalIgnoreCase)) ? 1 : 0;
        }

        if (icp.Countries.Count > 0 && !string.IsNullOrWhiteSpace(candidate.Location))
        {
            comparable++;
            hits += icp.Countries.Any(country => candidate.Location.Contains(country, StringComparison.OrdinalIgnoreCase)) ? 1 : 0;
        }

        return hasProfile && comparable > 0
            ? new Metric(string.Empty, (int)Math.Round(100.0 * hits / comparable, MidpointRounding.AwayFromZero), [ProfileEvidenceId], $"{comparable} karşılaştırılabilir profil alanından {hits} tanesi ICP ile uyumlu.")
            : Empty();
    }

    private static Metric DecisionAuthority(LeadAnalyzePromptCandidate candidate, LeadAnalysisIcp icp, bool hasProfile)
    {
        if (!hasProfile || string.IsNullOrWhiteSpace(candidate.JobTitle) || icp.JobTitles.Count == 0)
            return Empty();

        var match = icp.JobTitles.Any(title =>
            candidate.JobTitle.Contains(title, StringComparison.OrdinalIgnoreCase) || title.Contains(candidate.JobTitle, StringComparison.OrdinalIgnoreCase));
        return new Metric(string.Empty, match ? 80 : 30, [ProfileEvidenceId], match
            ? "Unvan ICP'deki karar verici/etkileyici pozisyonlarla eşleşiyor; yalnızca unvana dayanır."
            : "Unvan ICP'deki pozisyonlarla eşleşmiyor; yalnızca unvana dayanır.");
    }

    private static Metric Value(int value, List<Evidence> evidence, string summary) =>
        new(string.Empty, value, evidence.Select(item => item.Id).ToArray(), summary);

    private static Metric Empty() => new(string.Empty, null, [], NoEvidence);

    private static string Serialize(LeadAnalyzePromptCandidate candidate, List<Evidence> signals, List<Evidence> evidence, List<Metric> metrics)
    {
        var withValue = metrics.Where(metric => metric.Value is not null).ToList();
        var withoutValue = metrics.Where(metric => metric.Value is null).ToList();
        var labels = Criteria.ToDictionary(item => item.Criterion, item => item.Label, StringComparer.Ordinal);
        var needEvidence = signals
            .Where(signal => withValue.Any(metric => metric.Criterion is "need_signal" or "purchase_intent" && metric.EvidenceIds.Contains(signal.Id)))
            .Take(3)
            .ToList();

        var whyNotHigher = new List<string>();
        if (withoutValue.Count > 0)
            whyNotHigher.Add(Truncate("Kanıt bulunmayan kriterler: " + string.Join(", ", withoutValue.Select(metric => labels[metric.Criterion])) + "."));
        whyNotHigher.AddRange(withValue.Where(metric => metric.Value < 40).Select(metric => $"{Capitalize(labels[metric.Criterion])} düşük görünüyor."));

        var uncertainties = new List<string> { "Mock analiz: kurallara dayalı örnek bir değerlendirmedir, gerçek bir model çıktısı değildir." };
        if (withValue.Any(metric => metric.Criterion == "decision_authority"))
            uncertainties.Add("Karar yetkisi yalnızca unvandan çıkarıldı; doğrulanmadı.");

        var root = new JsonObject
        {
            ["metrics"] = new JsonArray(metrics.Select(metric => (JsonNode)new JsonObject
            {
                ["criterion"] = metric.Criterion,
                ["value"] = metric.Value,
                ["evidenceIds"] = new JsonArray(metric.EvidenceIds.Select(id => (JsonNode)id).ToArray()),
                ["summary"] = metric.Summary
            }).ToArray()),
            ["needSignals"] = new JsonArray(needEvidence.Select(signal => (JsonNode)new JsonObject
            {
                ["summary"] = signal.Summary,
                ["evidenceIds"] = new JsonArray(signal.Id)
            }).ToArray()),
            ["evidence"] = new JsonArray(evidence.Select(item => (JsonNode)new JsonObject
            {
                ["id"] = item.Id,
                ["sourceType"] = candidate.SourceType.ToString(),
                ["sourceUrl"] = item.SourceUrl,
                ["summary"] = item.Summary,
                ["observedAt"] = item.ObservedAt?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)
            }).ToArray()),
            ["uncertainties"] = ToArray(uncertainties),
            ["whyFit"] = ToArray(withValue.Where(metric => metric.Value >= 60).Select(metric => $"{Capitalize(labels[metric.Criterion])} için girdide kanıt var."))
            ,
            ["whyNotHigher"] = ToArray(whyNotHigher),
            ["missingData"] = ToArray(withoutValue.Select(metric => Capitalize(labels[metric.Criterion]))),
            ["summary"] = MockLabel + $"{withValue.Count} kriter için girdide kanıt bulundu, {withoutValue.Count} kriter boş (kanıt yok)."
        };
        return root.ToJsonString();
    }

    private static JsonArray ToArray(IEnumerable<string> values) =>
        new(values.Take(8).Select(value => (JsonNode)Truncate(value)).ToArray());

    private static string[] Terms(IReadOnlyList<string> values) =>
        values.Select(value => value.Trim()).Where(value => value.Length > 0).ToArray();

    private static int Count(string text, string[] terms) =>
        terms.Count(term => text.Contains(term, StringComparison.OrdinalIgnoreCase));

    private static string? SafeUrl(string? url) => HttpUrlRule.IsAllowed(url) ? url : null;

    private static string Truncate(string text) => text.Length <= MaxText ? text : text[..MaxText];

    private static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.GetCultureInfo("tr-TR")) + text[1..];

    private sealed record Evidence(string Id, string Summary, string? SourceUrl, DateTimeOffset? ObservedAt, string RawText);

    private sealed record Metric(string Criterion, int? Value, string[] EvidenceIds, string Summary);
}
