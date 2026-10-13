using LeadDiscovery.Web.ViewModels.Icp;

namespace LeadDiscovery.Web.ViewModels.Adapters;

/// <summary>Form hatası: <see cref="Key"/> boşsa model düzeyindedir (doğrulama özetinde görünür).</summary>
public sealed record FormError(string Key, string Message);

/// <summary>
/// v1 §12.4 doğrulama hatalarını (<c>errors</c>: istek alan yolu → mesajlar) form alanlarına bağlar. Sunucunun İngilizce
/// teknik mesajı kullanıcıya GÖSTERİLMEZ (v1 §12: istemci <c>type</c>/alana göre kendi Türkçe metnini üretir).
/// </summary>
public static class ContractErrors
{
    public const string UnknownFieldMessage = "Gönderilen bilgi sunucu tarafından kabul edilmedi. Alanları kontrol edip yeniden deneyin.";

    private const string StaleProposalMessage = "ICP önerisi sürümü eksik veya geçersiz. Sayfayı yenileyip yeniden deneyin.";

    /// <summary>"profile.negativeKeywords" → "NegativeKeywords"; dizi indeksi ve üst yollar atılır. Boş yol "" (model düzeyi).</summary>
    public static string ToModelKey(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        var last = path.Split('.', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? string.Empty;
        var bracket = last.IndexOf('[', StringComparison.Ordinal);
        if (bracket >= 0) last = last[..bracket];
        return last.Length == 0 ? string.Empty : char.ToUpperInvariant(last[0]) + last[1..];
    }

    /// <param name="problem">Doğrulama sorunu.</param>
    /// <param name="labels">Model anahtarı → kullanıcıya gösterilen alan etiketi. Listede olmayan alan model düzeyine düşer.</param>
    /// <param name="renames">Aynı alan adının farklı formda farklı karşılığı varsa (örn. kampanya <c>name</c> → <c>CampaignName</c>).</param>
    public static IReadOnlyList<FormError> ToFormErrors(
        ContractProblemException problem,
        IReadOnlyDictionary<string, string> labels,
        IReadOnlyDictionary<string, string>? renames = null)
    {
        var result = new List<FormError>();
        foreach (var path in problem.Errors.Keys.Order(StringComparer.Ordinal))
        {
            var key = renames is not null && renames.TryGetValue(path, out var renamed) ? renamed : ToModelKey(path);

            if (key is nameof(IcpApprovalInput.ProposalId) or nameof(IcpApprovalInput.ProposalVersion))
                result.Add(new FormError(key, StaleProposalMessage));
            else if (labels.TryGetValue(key, out var label))
                result.Add(new FormError(key, $"{label}: sunucu bu değeri kabul etmedi. Değeri kontrol edip yeniden deneyin."));
            else
                result.Add(new FormError(string.Empty, UnknownFieldMessage));
        }

        if (result.Count == 0) result.Add(new FormError(string.Empty, UnknownFieldMessage));

        // Aynı genel mesajı tekrarlama; başvuru kodunu bir kez ekle.
        var distinct = result.DistinctBy(e => (e.Key, e.Message)).ToList();
        if (TraceText(problem.TraceId) is { } trace) distinct.Add(new FormError(string.Empty, trace));
        return distinct;
    }

    /// <summary>Kullanıcıya gösterilecek başvuru kodu (v1: her Problem Details <c>traceId</c> taşır).</summary>
    public static string? TraceText(string? traceId) => string.IsNullOrWhiteSpace(traceId) ? null : $"Başvuru kodu: {traceId}";
}
