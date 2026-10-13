using System.ComponentModel.DataAnnotations;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Common;

namespace LeadDiscovery.Web.ViewModels.Icp;

/// <summary>
/// ICP onay formunun gönderdiği veri: v1 §6.4'e karşılık gelen <c>proposalId</c> + opak <c>proposalVersion</c> + TAM normalize profil.
/// Kısmi/“userEdits” gövdesi yoktur: onbir dizinin tamamı her zaman gönderilir, boş dizi “bilerek boş” demektir.
/// Her metin kriteri etiket düzenleyicisinin yönettiği satır sonu ayrımlı bir metindir (JavaScript kapalıyken düz textarea ile de
/// aynı biçimde çalışır); mecralar (<see cref="PlatformSuggestions"/>) onay kutularıdır.
/// </summary>
public sealed class IcpApprovalInput : IValidatableObject
{
    [Required(ErrorMessage = "ICP önerisi bilgisi eksik. Sayfayı yenileyip yeniden deneyin.")]
    public string? ProposalId { get; set; }

    /// <summary>Opak eşzamanlılık belirteci: aynen saklanır ve geri gönderilir; arayüz ayrıştırmaz, artırmaz, üretmez.</summary>
    [Required(ErrorMessage = "ICP öneri sürümü eksik. Sayfayı yenileyip yeniden deneyin.")]
    public string? ProposalVersion { get; set; }

    public string? Segments { get; set; }
    public string? Countries { get; set; }
    public string? Industries { get; set; }
    public string? SubIndustries { get; set; }
    public string? CompanySizes { get; set; }
    public string? JobTitles { get; set; }
    public string? Interests { get; set; }
    public string? PositiveKeywords { get; set; }
    public string? NegativeKeywords { get; set; }
    public string? NeedSignals { get; set; }

    /// <summary>Seçili mecralar (SourceType değerleri). Hiçbiri seçilmezse boş dizi gönderilir.</summary>
    public List<string>? PlatformSuggestions { get; set; }

    /// <summary>Bölüm anahtarına göre ham metin değeri.</summary>
    public string? ValueOf(string key) => key switch
    {
        nameof(Segments) => Segments,
        nameof(Countries) => Countries,
        nameof(Industries) => Industries,
        nameof(SubIndustries) => SubIndustries,
        nameof(CompanySizes) => CompanySizes,
        nameof(JobTitles) => JobTitles,
        nameof(Interests) => Interests,
        nameof(PositiveKeywords) => PositiveKeywords,
        nameof(NegativeKeywords) => NegativeKeywords,
        nameof(NeedSignals) => NeedSignals,
        _ => null
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(ProposalId) && !Guid.TryParse(ProposalId, out _))
            yield return new ValidationResult(
                "ICP önerisi bilgisi geçersiz. Sayfayı yenileyip yeniden deneyin.",
                new[] { nameof(ProposalId) });

        var total = 0;
        foreach (var section in IcpSections.All)
        {
            var error = ListText.Validate(ValueOf(section.Key), section.Label);
            if (error is not null) yield return new ValidationResult(error, new[] { section.Key });
            total += ListText.Split(ValueOf(section.Key)).Count;
        }

        var badCountry = ListText.Split(Countries).FirstOrDefault(c => !ContractCodeSets.IsCountryCode(c));
        if (badCountry is not null)
            yield return new ValidationResult(
                $"Hedef ülkeler: “{badCountry}” geçerli bir ISO ülke kodu değil. İki harfli kod yazın (örneğin GB, DE, TR).",
                new[] { nameof(Countries) });

        var badPlatform = (PlatformSuggestions ?? []).FirstOrDefault(p => !ContractEnums.SourceType.Contains(p, StringComparer.Ordinal));
        if (badPlatform is not null)
            yield return new ValidationResult("Önerilen mecralar: listede olmayan bir mecra seçildi.", new[] { nameof(PlatformSuggestions) });

        if (total == 0)
            yield return new ValidationResult(
                "Onaylamak için en az bir kriter gerekir. Bir öneriyi koruyun veya kendi kriterinizi ekleyin.",
                new[] { string.Empty });
    }

    /// <summary>Tam normalize profil: onbir dizinin hepsi her zaman mevcuttur. Ülke kodları büyük harfe çevrilir.</summary>
    public IcpProfileDto ToProfile() => new(
        ListText.Split(Segments),
        ListText.Split(Countries).Select(c => c.ToUpperInvariant()).Distinct(StringComparer.Ordinal).ToList(),
        ListText.Split(Industries),
        ListText.Split(SubIndustries),
        ListText.Split(CompanySizes),
        ListText.Split(JobTitles),
        ListText.Split(Interests),
        ListText.Split(PositiveKeywords),
        ListText.Split(NegativeKeywords),
        (PlatformSuggestions ?? []).Distinct(StringComparer.Ordinal).ToList(),
        ListText.Split(NeedSignals));

    public ApproveIcpRequestDto ToRequest() => new(ProposalId!, ProposalVersion!, ToProfile());
}
