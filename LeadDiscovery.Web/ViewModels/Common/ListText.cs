namespace LeadDiscovery.Web.ViewModels.Common;

/// <summary>
/// Etiket düzenleyicisinin (tag editor) gönderdiği alanı yönetir: değerler satır sonuyla ayrılmış tek metin alanıdır.
/// JavaScript kapalıyken de (düz textarea) aynı biçimde çalışır.
/// </summary>
public static class ListText
{
    public const int MaxItemLength = 80;
    public const int MaxItems = 40;

    private static readonly char[] LineBreaks = ['\r', '\n'];

    public static List<string> Split(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new List<string>();

        var seen = new HashSet<string>(StringComparer.Create(ViewText.Tr, ignoreCase: true));
        var result = new List<string>();
        foreach (var raw in text.Split(LineBreaks, StringSplitOptions.RemoveEmptyEntries))
        {
            var item = raw.Trim();
            if (item.Length > 0 && seen.Add(item)) result.Add(item);
        }
        return result;
    }

    public static string Join(IEnumerable<string>? items) => items is null ? string.Empty : string.Join("\n", items);

    /// <summary>Geçersizse Türkçe hata metni, geçerliyse null döner.</summary>
    public static string? Validate(string? text, string label)
    {
        var items = Split(text);
        if (items.Count > MaxItems) return $"{label}: en fazla {MaxItems} değer girilebilir.";
        var tooLong = items.FirstOrDefault(i => i.Length > MaxItemLength);
        return tooLong is null ? null : $"{label}: her değer en fazla {MaxItemLength} karakter olabilir.";
    }
}
