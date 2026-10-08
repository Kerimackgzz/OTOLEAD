namespace LeadDiscovery.Application.Abstractions.AI.Sources;

/// <summary>
/// API v1 <c>SourceType</c> enum'u (docs/api-contracts/v1.md §3.2). JSON'da değişmez İngilizce string olarak
/// taşınır; değer eklemek veya yeniden adlandırmak sözleşme değişikliğidir.
/// </summary>
public enum SourceType
{
    LinkedIn,
    Reddit,
    CompanyWebsite,
    IndustryForum,
    OtherPermitted,
    Mock
}
