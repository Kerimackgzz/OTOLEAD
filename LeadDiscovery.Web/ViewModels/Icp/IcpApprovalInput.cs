using System.ComponentModel.DataAnnotations;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Common;

namespace LeadDiscovery.Web.ViewModels.Icp;

/// <summary>
/// ICP onay formunun gönderdiği veri. Her kriter, etiket düzenleyicisinin yönettiği satır sonu ayrımlı bir metindir
/// (JavaScript kapalıyken düz textarea ile de aynı biçimde çalışır).
/// </summary>
public sealed class IcpApprovalInput : IValidatableObject
{
    [Required]
    public string? ProposalId { get; set; }

    public string? Segments { get; set; }
    public string? Countries { get; set; }
    public string? Industries { get; set; }
    public string? SubIndustries { get; set; }
    public string? CompanySizes { get; set; }
    public string? JobTitles { get; set; }
    public string? Interests { get; set; }
    public string? PositiveKeywords { get; set; }
    public string? NegativeKeywords { get; set; }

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
        _ => null
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var total = 0;
        foreach (var section in IcpSections.All)
        {
            var error = ListText.Validate(ValueOf(section.Key), section.Label);
            if (error is not null) yield return new ValidationResult(error, new[] { section.Key });
            total += ListText.Split(ValueOf(section.Key)).Count;
        }

        if (total == 0)
            yield return new ValidationResult(
                "Onaylamak için en az bir kriter gerekir. Bir öneriyi koruyun veya kendi kriterinizi ekleyin.",
                new[] { string.Empty });
    }

    public IcpCriteriaDto ToCriteria() => new(
        ListText.Split(Segments), ListText.Split(Countries), ListText.Split(Industries),
        ListText.Split(SubIndustries), ListText.Split(CompanySizes), ListText.Split(JobTitles),
        ListText.Split(Interests), ListText.Split(PositiveKeywords), ListText.Split(NegativeKeywords));
}
