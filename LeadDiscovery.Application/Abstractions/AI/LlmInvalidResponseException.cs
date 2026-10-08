namespace LeadDiscovery.Application.Abstractions.AI;

/// <summary>
/// Yanıt alındı ama JSON değil ya da şemaya/anlamsal kurallara uymuyor (onarım denemeleri de tükendi).
/// Ham model içeriğini ve ihlal edilen değerleri TAŞIMAZ; yalnızca ihlalin konumu ve kuralı bulunur.
/// </summary>
public sealed class LlmInvalidResponseException : LlmProviderException
{
    /// <param name="validationErrors">Yalnızca <c>"/konum: kural"</c> biçiminde güvenli dizgeler; değer veya model metni içermemelidir.</param>
    public LlmInvalidResponseException(string promptVersion, int attempts, IReadOnlyList<string> validationErrors)
        : base(
            LlmFailureKind.InvalidResponse,
            $"LLM yanıtı '{promptVersion}' için {attempts} denemede geçerli JSON/şema üretmedi.",
            null)
    {
        PromptVersion = promptVersion;
        Attempts = attempts;
        ValidationErrors = validationErrors.ToList();
    }

    public string PromptVersion { get; }

    public int Attempts { get; }

    /// <summary><c>"/countries/0: pattern"</c> biçiminde konum ve kural; değer veya model metni içermez.</summary>
    public IReadOnlyList<string> ValidationErrors { get; }
}
