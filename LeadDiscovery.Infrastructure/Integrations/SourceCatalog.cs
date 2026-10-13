using LeadDiscovery.Application.Abstractions.AI.Sources;

namespace LeadDiscovery.Infrastructure.Integrations;

/// <summary>
/// Bilinen kaynakların erişim durumu. Şu an YALNIZCA <see cref="SourceType.Mock"/> kullanılabilir; gerçek kaynaklar için
/// izinli API erişimi ve hukuki inceleme tamamlanmadan durum değiştirilmemelidir. Bu liste bir hukuki görüş değildir.
/// Her <see cref="SourceType"/> değerinin tam olarak bir kaydı vardır (testle korunur).
/// </summary>
public static class SourceCatalog
{
    public static readonly SourceDescriptor Mock = new()
    {
        SourceType = SourceType.Mock,
        DisplayName = "DEMO — örnek (mock) aday kaynağı",
        AccessMode = SourceAccessMode.MockOnly,
        Availability = SourceAvailability.Available,
        AccessNotes = "Kurgusal örnek veri. Gerçek kişi/şirket değildir; sonuçlar gerçek aday olarak sunulmamalıdır."
    };

    public static readonly IReadOnlyList<SourceDescriptor> All =
    [
        Mock,
        new SourceDescriptor
        {
            SourceType = SourceType.LinkedIn,
            DisplayName = "LinkedIn",
            AccessMode = SourceAccessMode.OfficialApi,
            Availability = SourceAvailability.RequiresApproval,
            RequiresCredentials = true,
            AccessNotes = "Aday araması yalnızca LinkedIn'in izin verdiği resmî program/API erişimiyle yapılabilir; erişim onayı yoksa entegre edilmez. Scraping ve otomatik mesaj yoktur."
        },
        new SourceDescriptor
        {
            SourceType = SourceType.Reddit,
            DisplayName = "Reddit",
            AccessMode = SourceAccessMode.OfficialApi,
            Availability = SourceAvailability.NotConfigured,
            RequiresCredentials = true,
            AccessNotes = "Yalnızca resmî API ve güncel kullanım koşullarıyla; ticari kullanım koşulları ve kişisel veri işleme dayanağı (UK GDPR) doğrulanmadan etkinleştirilmez."
        },
        new SourceDescriptor
        {
            SourceType = SourceType.CompanyWebsite,
            DisplayName = "Şirket web siteleri",
            AccessMode = SourceAccessMode.PublicWebWithPermission,
            Availability = SourceAvailability.NotConfigured,
            AccessNotes = "Yalnızca robots.txt ve site koşullarının izin verdiği herkese açık sayfalar. Kişisel iletişim bilgisi toplama ayrıca hukuki inceleme gerektirir."
        },
        new SourceDescriptor
        {
            SourceType = SourceType.IndustryForum,
            DisplayName = "Sektörel forumlar",
            AccessMode = SourceAccessMode.PublicWebWithPermission,
            Availability = SourceAvailability.NotConfigured,
            AccessNotes = "Her forumun kullanım koşulları ve API/RSS izni ayrı ayrı doğrulanmalıdır."
        },
        new SourceDescriptor
        {
            SourceType = SourceType.OtherPermitted,
            DisplayName = "Kullanıcı içe aktarımı",
            AccessMode = SourceAccessMode.ManualImport,
            Availability = SourceAvailability.NotConfigured,
            AccessNotes = "Kullanıcının kendi yasal olarak elde ettiği listeleri (ör. CSV) içe aktarması; hukuki sorumluluk kullanıcıdadır ve kaynak etiketlenir."
        }
    ];

    public static SourceDescriptor? Find(SourceType sourceType) =>
        All.FirstOrDefault(descriptor => descriptor.SourceType == sourceType);
}
