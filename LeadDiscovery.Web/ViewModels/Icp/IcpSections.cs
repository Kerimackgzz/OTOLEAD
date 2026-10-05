namespace LeadDiscovery.Web.ViewModels.Icp;

/// <summary>ICP'nin düzenlenebilir bir liste kriteri. <see cref="Key"/>, <see cref="IcpApprovalInput"/> özellik adıyla aynıdır.</summary>
public sealed record IcpSectionDefinition(string Key, string Group, string Label, string Help, string Placeholder);

public static class IcpSections
{
    public const string GroupWho = "Kimi hedefliyoruz";
    public const string GroupHow = "Adayı nasıl tanıyacağız";

    public static readonly IReadOnlyList<IcpSectionDefinition> All = new[]
    {
        new IcpSectionDefinition(nameof(IcpApprovalInput.Segments), GroupWho, "Hedef segmentler",
            "Ulaşmak istediğiniz müşteri grupları.", "Segment ekleyin"),
        new IcpSectionDefinition(nameof(IcpApprovalInput.Countries), GroupWho, "Hedef ülkeler",
            "Adayların bulunması gereken ülkeler.", "Ülke ekleyin"),
        new IcpSectionDefinition(nameof(IcpApprovalInput.Industries), GroupWho, "Sektörler",
            "Ana sektörler.", "Sektör ekleyin"),
        new IcpSectionDefinition(nameof(IcpApprovalInput.SubIndustries), GroupWho, "Alt sektörler",
            "Daha dar iş kolları.", "Alt sektör ekleyin"),
        new IcpSectionDefinition(nameof(IcpApprovalInput.CompanySizes), GroupWho, "Şirket büyüklüğü",
            "Kurumsal (B2B) satışta kullanılır; bireysel satışta boş bırakılabilir.", "Büyüklük ekleyin"),
        new IcpSectionDefinition(nameof(IcpApprovalInput.JobTitles), GroupWho, "Karar verici pozisyonlar",
            "Kurumsal (B2B) satışta kullanılır; bireysel satışta boş bırakılabilir.", "Pozisyon ekleyin"),
        new IcpSectionDefinition(nameof(IcpApprovalInput.Interests), GroupHow, "İlgi alanları",
            "Uygun adayların ilgilendiği konular.", "İlgi alanı ekleyin"),
        new IcpSectionDefinition(nameof(IcpApprovalInput.PositiveKeywords), GroupHow, "Pozitif anahtar kelimeler",
            "Uygun adayları işaret eden ifadeler.", "Anahtar kelime ekleyin"),
        new IcpSectionDefinition(nameof(IcpApprovalInput.NegativeKeywords), GroupHow, "Negatif anahtar kelimeler",
            "Bu ifadeleri içeren adaylar ön filtrede elenir.", "Elenecek ifade ekleyin")
    };
}
