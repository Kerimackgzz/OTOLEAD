using LeadDiscovery.Web.ViewModels.Adapters;

namespace LeadDiscovery.Tests.Frontend;

/// <summary>
/// docs/api-contracts/v1.md §9 null-bilinçli puanlama formülünün bağımsız referans uygulaması. YALNIZCA testlerde kullanılır:
/// üretim kodu skoru hesaplamaz (skoru backend hesaplar); bu sınıf DEMO fixture'ının formülle tutarlı olduğunu kanıtlar.
/// </summary>
internal static class V1ScoringReference
{
    /// <summary>Fixture'daki <c>weightVersion = b2c-v1</c> yapılandırılmış ağırlıkları (toplam 1).</summary>
    public static readonly IReadOnlyDictionary<string, decimal> B2cV1 = new Dictionary<string, decimal>
    {
        ["purchase_intent"] = 0.30m,
        ["need_signal"] = 0.15m,
        ["product_fit"] = 0.15m,
        ["customer_fit"] = 0.10m,
        ["price_fit"] = 0.10m,
        ["activity"] = 0.08m,
        ["interest_fit"] = 0.05m,
        ["purchase_timing"] = 0.05m,
        ["decision_authority"] = 0.02m
    };

    public sealed record Result(int? TotalScore, string? Category, int Confidence);

    public static Result Compute(IReadOnlyDictionary<string, decimal> weights, IReadOnlyList<AnalysisMetricDto> metrics)
    {
        // A: değeri null olmayan ölçütler. coverage = Σ wᵢ (i ∈ A).
        var available = metrics.Where(m => m.Value is not null).ToList();
        if (available.Count == 0) return new Result(null, null, 0);

        var coverage = available.Sum(m => weights[m.Criterion]);
        var weighted = available.Sum(m => m.Value!.Value * (weights[m.Criterion] / coverage));
        var total = Math.Clamp((int)Math.Round(weighted, MidpointRounding.AwayFromZero), 0, 100);

        // E: değeri null olmayan ve en az bir kanıt kimliği taşıyan ölçütler. confidence = 100 × Σ wᵢ (i ∈ E).
        var supported = available.Where(m => m.EvidenceIds.Count > 0).Sum(m => weights[m.Criterion]);
        var confidence = Math.Clamp((int)Math.Round(100 * supported, MidpointRounding.AwayFromZero), 0, 100);

        return new Result(total, CategoryOf(total), confidence);
    }

    /// <summary>v1 §8.4 eşikleri (kapsayıcı).</summary>
    public static string CategoryOf(int total) => total switch
    {
        >= 81 => "Hot",
        >= 61 => "Warm",
        >= 41 => "Potential",
        >= 21 => "Cold",
        _ => "OutOfScope"
    };

    /// <summary>Null'u sıfır sayan YANLIŞ hesap (v1 açıkça yasaklar); fixture'ın bunu kullanmadığını göstermek için.</summary>
    public static int NullAsZeroTotal(IReadOnlyDictionary<string, decimal> weights, IReadOnlyList<AnalysisMetricDto> metrics) =>
        (int)Math.Round(metrics.Sum(m => (m.Value ?? 0) * weights[m.Criterion]), MidpointRounding.AwayFromZero);
}
