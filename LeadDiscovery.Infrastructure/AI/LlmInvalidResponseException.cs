using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Infrastructure.AI;

/// <summary>
/// Yanıt alındı ama JSON değil ya da şemaya/anlamsal kurallara uymuyor (onarım denemeleri de tükendi).
/// Ham model içeriğini ve ihlal edilen değerleri TAŞIMAZ; yalnızca ihlalin konumu ve kuralı bulunur.
/// </summary>
public sealed class LlmInvalidResponseException : LlmProviderException
{
    public LlmInvalidResponseException(string promptVersion, int attempts, IReadOnlyList<SchemaViolation> violations)
        : base(
            LlmFailureKind.InvalidResponse,
            $"LLM yanıtı '{promptVersion}' için {attempts} denemede geçerli JSON/şema üretmedi.",
            null,
            null)
    {
        PromptVersion = promptVersion;
        Attempts = attempts;
        ValidationErrors = violations.Select(violation => violation.ToSafeString()).ToList();
    }

    public string PromptVersion { get; }

    public int Attempts { get; }

    /// <summary><c>"/countries/0: pattern"</c> biçiminde konum ve kural; değer veya model metni içermez.</summary>
    public IReadOnlyList<string> ValidationErrors { get; }
}
