namespace LeadDiscovery.Infrastructure.AI.Validation;

/// <summary>
/// Şema veya anlamsal kural ihlali. <see cref="Message"/> yalnızca modele onarım isteği gönderirken kullanılır
/// (model kendi çıktısının parçalarını görebilir); dışarıya yalnızca <see cref="ToSafeString"/> çıkar.
/// </summary>
/// <param name="Path">JSON pointer konumu, ör. <c>/countries/0</c>; kök için <c>/</c>.</param>
/// <param name="Keyword">İhlal edilen kural, ör. <c>pattern</c>, <c>json</c>, <c>semantic.evidenceIds</c>.</param>
/// <param name="Message">İnsan-okur ayrıntı; model çıktısından parça içerebilir.</param>
public sealed record SchemaViolation(string Path, string Keyword, string Message)
{
    public string ToSafeString() => $"{Path}: {Keyword}";
}
