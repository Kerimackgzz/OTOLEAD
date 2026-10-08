namespace LeadDiscovery.Web.ViewModels.Common;

/// <summary>Skor kategorisinin sunum karşılığı. Kategori BACKEND tarafından atanır; arayüz skordan yeniden türetmez.</summary>
public enum LeadCategory
{
    Unknown = 0,
    Hot,
    Warm,
    Potential,
    Cold,
    OutOfScope
}

public static class LeadCategoryExtensions
{
    /// <summary>API değerlerini (Hot, Warm, Potential, Cold, OutOfScope) sunum enum'una çevirir.</summary>
    public static LeadCategory ParseCategory(string? value) =>
        Enum.TryParse<LeadCategory>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : LeadCategory.Unknown;

    /// <summary>Filtre sorgusunda ve API'de kullanılan değer.</summary>
    public static string ToApiValue(this LeadCategory category) => category.ToString();

    public static string Label(this LeadCategory category) => category switch
    {
        LeadCategory.Hot => "Sıcak",
        LeadCategory.Warm => "Ilık",
        LeadCategory.Potential => "Potansiyel",
        LeadCategory.Cold => "Soğuk",
        LeadCategory.OutOfScope => "Hedef dışı",
        _ => "Kategorisiz"
    };

    public static string LongLabel(this LeadCategory category) => category switch
    {
        LeadCategory.OutOfScope => "Hedef dışı",
        LeadCategory.Unknown => "Kategorisiz",
        _ => category.Label() + " lead"
    };

    /// <summary>Kategorinin skor aralığı (ortak prompt, Aşama 6). Yalnızca açıklama metni içindir.</summary>
    public static string ScoreRange(this LeadCategory category) => category switch
    {
        LeadCategory.Hot => "81–100",
        LeadCategory.Warm => "61–80",
        LeadCategory.Potential => "41–60",
        LeadCategory.Cold => "21–40",
        LeadCategory.OutOfScope => "0–20",
        _ => "—"
    };

    public static string CssClass(this LeadCategory category) => category switch
    {
        LeadCategory.Hot => "cat-hot",
        LeadCategory.Warm => "cat-warm",
        LeadCategory.Potential => "cat-potential",
        LeadCategory.Cold => "cat-cold",
        LeadCategory.OutOfScope => "cat-out",
        _ => "cat-unknown"
    };

    /// <summary>Filtre panelinde gösterilecek sıra: en sıcaktan hedef dışına.</summary>
    public static readonly IReadOnlyList<LeadCategory> FilterOrder = new[]
    {
        LeadCategory.Hot, LeadCategory.Warm, LeadCategory.Potential, LeadCategory.Cold, LeadCategory.OutOfScope
    };
}
